import { useEffect, useState } from "react";
import { getAccounts, getDropdowns, getFxRates, submitBulkPayment } from "../../api/bulkPaymentApi";
import { uploadDocuments } from "../../api/documentsApi";
import { useToast } from "../../context/ToastContext";

const emptyRow = () => ({
  beneficiaryName: "",
  iban: "",
  bic: "",
  currency: "USD",
  amount: "",
  sendAmount: "",
  countryCode: "",
  purposeCode: "",
});

// FX rates from the API are quoted as "home currency per 1 unit of currency" — converting
// fromCurrency -> toCurrency is (amount * fromRate) / toRate. Returns "" when a rate is missing
// (rates dict not loaded yet, or an unrecognized currency code) so inputs render blank instead
// of NaN/garbage.
function convertAmount(rawAmount, fromCurrency, toCurrency, rates) {
  const value = parseFloat(rawAmount);
  if (!Number.isFinite(value)) return "";
  if (fromCurrency === toCurrency) return value;
  const fromRate = rates[fromCurrency];
  const toRate = rates[toCurrency];
  if (!fromRate || !toRate) return "";
  return Math.round(value * (fromRate / toRate) * 100) / 100;
}

export default function BulkPayment() {
  const [accounts, setAccounts] = useState([]);
  const [dropdowns, setDropdowns] = useState({ currencies: [], countries: [], purpose_codes: [] });
  const [fxRates, setFxRates] = useState({});
  const [remitterAccountId, setRemitterAccountId] = useState("");
  const [rows, setRows] = useState([emptyRow()]);
  const [documentFiles, setDocumentFiles] = useState([]);
  // Bumped after every submit to force-remount the file input below — native <input
  // type="file"> is uncontrolled, so clearing `documentFiles` in state doesn't clear the
  // filename the browser displays inside the input itself; remounting via `key` does.
  const [fileInputKey, setFileInputKey] = useState(0);
  const [submitting, setSubmitting] = useState(false);
  const [result, setResult] = useState(null);
  const { showToast } = useToast();

  const remitterCurrency = accounts.find((a) => a.account_id === remitterAccountId)?.currency || "USD";

  useEffect(() => {
    getAccounts().then(setAccounts).catch(() => setAccounts([]));
    getDropdowns().then(setDropdowns).catch(() => {});
    getFxRates().then(setFxRates).catch(() => setFxRates({}));
  }, []);

  useEffect(() => {
    if (accounts.length && !remitterAccountId) {
      setRemitterAccountId(accounts[0].account_id);
    }
  }, [accounts, remitterAccountId]);

  // Keep every row's "you send" preview in sync whenever the remitter account (and therefore
  // its currency) or the live rates change — not just when the user edits an amount directly.
  useEffect(() => {
    setRows((prev) =>
      prev.map((r) => {
        const converted = convertAmount(r.amount, r.currency, remitterCurrency, fxRates);
        return { ...r, sendAmount: converted === "" ? "" : String(converted) };
      })
    );
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [remitterCurrency, fxRates]);

  const updateRow = (index, field, value) => {
    setRows((prev) =>
      prev.map((r, i) => {
        if (i !== index) return r;
        if (field === "currency") {
          const converted = convertAmount(r.amount, value, remitterCurrency, fxRates);
          return { ...r, currency: value, sendAmount: converted === "" ? "" : String(converted) };
        }
        return { ...r, [field]: value };
      })
    );
  };

  // Bidirectional: editing the beneficiary-currency amount recalculates the remitter-currency
  // preview, and vice versa, so the user can type into either field.
  const updateAmount = (index, value) => {
    setRows((prev) =>
      prev.map((r, i) => {
        if (i !== index) return r;
        const converted = convertAmount(value, r.currency, remitterCurrency, fxRates);
        return { ...r, amount: value, sendAmount: converted === "" ? "" : String(converted) };
      })
    );
  };

  const updateSendAmount = (index, value) => {
    setRows((prev) =>
      prev.map((r, i) => {
        if (i !== index) return r;
        const converted = convertAmount(value, remitterCurrency, r.currency, fxRates);
        return { ...r, sendAmount: value, amount: converted === "" ? "" : String(converted) };
      })
    );
  };

  const addRow = () => setRows((prev) => [...prev, emptyRow()]);
  const removeRow = (index) => setRows((prev) => prev.filter((_, i) => i !== index));

  const handleSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    setResult(null);
    try {
      const payload = {
        remitter_account_id: remitterAccountId,
        currency: remitterCurrency,
        rows: rows.map((r) => ({
          beneficiary_name: r.beneficiaryName,
          iban: r.iban || null,
          bic: r.bic || null,
          currency: r.currency,
          amount: parseFloat(r.amount),
          country_code: r.countryCode || null,
          purpose_code: r.purposeCode || null,
        })),
      };
      const res = await submitBulkPayment(payload);
      setResult(res);
      if (res.success) {
        showToast("Bulk payment submitted for approval.", "success");
        setRows([emptyRow()]);
        // The submitted amount is held against the remitter account immediately (see
        // BulkPaymentService.SubmitJobAsync), so refetch accounts now to reflect the new
        // balance without the customer needing to reload the page themselves.
        getAccounts().then(setAccounts).catch(() => {});

        // The job only exists once submission succeeds, so any attached documents upload as a
        // follow-up call against the new job_id rather than being part of the submit payload.
        if (documentFiles.length > 0) {
          try {
            await uploadDocuments(res.job_id, documentFiles);
            showToast(`${documentFiles.length} document(s) attached.`, "success");
          } catch (uploadErr) {
            showToast(
              uploadErr.response?.data?.message || "Payment submitted, but attaching documents failed.",
              "error"
            );
          }
          setDocumentFiles([]);
        }
        setFileInputKey((k) => k + 1);
      } else {
        showToast(res.message, "error");
      }
    } catch (err) {
      showToast(err.response?.data?.message || "Submission failed.", "error");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="page">
      <h1>New bulk payment</h1>

      <div className="card">
        <div className="field" style={{ marginBottom: 0 }}>
          <label>Remitter account</label>
          <select value={remitterAccountId} onChange={(e) => setRemitterAccountId(e.target.value)}>
            {accounts.map((a) => (
              <option key={a.account_id} value={a.account_id}>
                {a.name} — {a.currency} {a.available_balance?.toLocaleString()}
              </option>
            ))}
          </select>
        </div>
      </div>

      <form onSubmit={handleSubmit} style={{ marginTop: 16 }}>
        {rows.map((row, index) => (
          <div className="card" key={index}>
            <div className="flex-between">
              <h3 style={{ marginBottom: 0 }}>Beneficiary {index + 1}</h3>
              {rows.length > 1 && (
                <button type="button" className="btn btn-danger btn-sm" onClick={() => removeRow(index)}>
                  Remove
                </button>
              )}
            </div>
            {/* Who is being paid */}
            <div className="form-grid" style={{ marginTop: 16 }}>
              <div className="field">
                <label>Beneficiary name</label>
                <input value={row.beneficiaryName} onChange={(e) => updateRow(index, "beneficiaryName", e.target.value)} required />
              </div>
              <div className="field">
                <label>IBAN</label>
                <input value={row.iban} onChange={(e) => updateRow(index, "iban", e.target.value)} />
              </div>
              <div className="field">
                <label>BIC / SWIFT</label>
                <input value={row.bic} onChange={(e) => updateRow(index, "bic", e.target.value)} />
              </div>
              <div className="field">
                <label>Country</label>
                <select value={row.countryCode} onChange={(e) => updateRow(index, "countryCode", e.target.value)}>
                  <option value="">—</option>
                  {dropdowns.countries.map((c) => (
                    <option key={c.code} value={c.code}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>Purpose</label>
                <select value={row.purposeCode} onChange={(e) => updateRow(index, "purposeCode", e.target.value)}>
                  <option value="">—</option>
                  {dropdowns.purpose_codes.map((p) => (
                    <option key={p.code} value={p.code}>
                      {p.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {/* How much: currency and the linked receive/send amounts always sit together */}
            <div className="form-grid form-grid-amounts">
              <div className="field">
                <label>Currency</label>
                <select value={row.currency} onChange={(e) => updateRow(index, "currency", e.target.value)}>
                  {dropdowns.currencies.map((c) => (
                    <option key={c.code} value={c.code}>
                      {c.code}
                    </option>
                  ))}
                </select>
              </div>
              {row.currency === remitterCurrency ? (
                <div className="field">
                  <label>Amount</label>
                  <input
                    type="number"
                    min="0"
                    step="0.01"
                    value={row.amount}
                    onChange={(e) => updateAmount(index, e.target.value)}
                    required
                  />
                </div>
              ) : (
                <>
                  <div className="field">
                    <label>Beneficiary receives ({row.currency})</label>
                    <input
                      type="number"
                      min="0"
                      step="0.01"
                      value={row.amount}
                      onChange={(e) => updateAmount(index, e.target.value)}
                      required
                    />
                  </div>
                  <div className="field">
                    <label>You send ({remitterCurrency})</label>
                    <input
                      type="number"
                      min="0"
                      step="0.01"
                      value={row.sendAmount}
                      onChange={(e) => updateSendAmount(index, e.target.value)}
                      placeholder={fxRates[row.currency] && fxRates[remitterCurrency] ? "" : "Rate unavailable"}
                    />
                    {fxRates[row.currency] && fxRates[remitterCurrency] && (
                      <span style={{ fontSize: "var(--font-size-sm)", color: "var(--color-text-light)" }}>
                        1 {row.currency} ≈ {(fxRates[row.currency] / fxRates[remitterCurrency]).toFixed(4)} {remitterCurrency}
                      </span>
                    )}
                  </div>
                </>
              )}
            </div>
          </div>
        ))}

        <div className="card">
          <div className="field" style={{ marginBottom: 0 }}>
            <label>Supporting documents (optional)</label>
            <input
              key={fileInputKey}
              type="file"
              multiple
              onChange={(e) => setDocumentFiles(Array.from(e.target.files))}
            />
            {documentFiles.length > 0 && (
              <span style={{ fontSize: "var(--font-size-sm)", color: "var(--color-text-light)" }}>
                {documentFiles.length} file(s) selected — uploaded once the payment is submitted.
              </span>
            )}
          </div>
        </div>

        <div className="flex-between" style={{ marginTop: 16 }}>
          <button type="button" className="btn btn-secondary" onClick={addRow}>
            + Add beneficiary
          </button>
          <button type="submit" className="btn btn-primary" disabled={submitting}>
            {submitting ? "Submitting…" : "Submit for approval"}
          </button>
        </div>
      </form>

      {result && !result.success && <div className="alert alert-error" style={{ marginTop: 16 }}>{result.message}</div>}
      {result && result.success && (
        <div className="alert alert-success" style={{ marginTop: 16 }}>
          {result.message} Job ID: {result.job_id}
        </div>
      )}
    </div>
  );
}
