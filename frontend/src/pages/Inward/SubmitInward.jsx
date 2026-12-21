import { useEffect, useState } from "react";
import { getInwardCustomers, getInwardPayment, submitInwardPayment } from "../../api/inwardApi";
import Field from "../../components/Field/Field";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";

const today = () => new Date().toISOString().slice(0, 10);

const emptyForm = () => ({
  reference: "",
  valueDate: today(),
  currency: "USD",
  amount: "",
  senderName: "",
  senderCountry: "",
  senderBankBic: "",
  beneficiaryAccount: "",
  beneficiaryName: "",
  purpose: "",
  charges: "OUR",
});

export default function SubmitInward() {
  const [form, setForm] = useState(emptyForm);
  const [customers, setCustomers] = useState([]);
  const [pickedCustomer, setPickedCustomer] = useState("");
  const [created, setCreated] = useState(null); // { message, payment }
  const [submitting, setSubmitting] = useState(false);
  const { showToast } = useToast();

  useEffect(() => {
    getInwardCustomers().then(setCustomers).catch(() => setCustomers([]));
  }, []);

  const update = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));

  // Picking a customer only pre-fills the beneficiary fields — they stay editable so a wrong
  // name or an unknown account can still be entered on purpose to test the exception path.
  const pickCustomer = (username) => {
    setPickedCustomer(username);
    const c = customers.find((x) => x.username === username);
    if (!c) return;
    const account = c.accounts.find((a) => a.currency === form.currency) || c.accounts[0];
    setForm((f) => ({
      ...f,
      beneficiaryName: c.full_name,
      beneficiaryAccount: account?.account_id || "",
      currency: account?.currency || f.currency,
    }));
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const result = await submitInwardPayment({
        reference: form.reference,
        value_date: form.valueDate,
        currency: form.currency,
        amount: Number(form.amount),
        sender_name: form.senderName,
        sender_country: form.senderCountry || null,
        sender_bank_bic: form.senderBankBic || null,
        beneficiary_account: form.beneficiaryAccount,
        beneficiary_name: form.beneficiaryName,
        purpose: form.purpose || null,
        charges: form.charges,
      });
      const detail = await getInwardPayment(result.payment_id);
      setCreated({ message: result.message, payment: detail.payment });
      showToast(result.message, "success");
      setForm(emptyForm());
      setPickedCustomer("");
    } catch (err) {
      showToast(getErrorMessage(err, "Could not submit the inward payment."), "error");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="page">
      <h1>Submit Inward Payment</h1>
      <p style={{ color: "var(--color-text-light)", marginBottom: 16 }}>
        Enter an incoming international payment. A mock MT103 is generated and stored, and the payment waits for the partner
        bank&apos;s cover (MT910 / MT942) before it can be credited.
      </p>

      <form className="card" onSubmit={handleSubmit}>
        <h3>Payment details</h3>
        <div className="form-grid">
          <Field label="Reference (:20:)">
            <input value={form.reference} onChange={update("reference")} maxLength={16} required placeholder="e.g. INW20261221A" />
          </Field>
          <Field label="Value date">
            <input type="date" value={form.valueDate} onChange={update("valueDate")} required />
          </Field>
          <Field label="Currency">
            <input value={form.currency} onChange={update("currency")} maxLength={3} required style={{ textTransform: "uppercase" }} />
          </Field>
          <Field label="Amount">
            <input type="number" step="0.01" min="0.01" value={form.amount} onChange={update("amount")} required />
          </Field>
          <Field label="Charges">
            <select value={form.charges} onChange={update("charges")}>
              <option value="OUR">OUR</option>
              <option value="SHA">SHA</option>
              <option value="BEN">BEN</option>
            </select>
          </Field>
          <Field label="Purpose">
            <input value={form.purpose} onChange={update("purpose")} placeholder="e.g. Invoice payment" />
          </Field>
        </div>

        <h3 style={{ marginTop: 24 }}>Sender</h3>
        <div className="form-grid">
          <Field label="Sender name">
            <input value={form.senderName} onChange={update("senderName")} required />
          </Field>
          <Field label="Sender country">
            <input value={form.senderCountry} onChange={update("senderCountry")} placeholder="e.g. GB" />
          </Field>
          <Field label="Sender bank BIC">
            <input value={form.senderBankBic} onChange={update("senderBankBic")} placeholder="e.g. BARCGB22" />
          </Field>
        </div>

        <h3 style={{ marginTop: 24 }}>Beneficiary</h3>
        <div className="form-grid">
          <Field label="Pick a customer (optional)">
            <select value={pickedCustomer} onChange={(e) => pickCustomer(e.target.value)}>
              <option value="">— Enter manually —</option>
              {customers.map((c) => (
                <option key={c.username} value={c.username}>
                  {c.full_name} ({c.username})
                </option>
              ))}
            </select>
          </Field>
          <Field label="Beneficiary account">
            <input value={form.beneficiaryAccount} onChange={update("beneficiaryAccount")} required placeholder="Account id or IBAN" />
          </Field>
          <Field label="Beneficiary name">
            <input value={form.beneficiaryName} onChange={update("beneficiaryName")} required />
          </Field>
        </div>

        <div style={{ marginTop: 24 }}>
          <button className="btn btn-primary" type="submit" disabled={submitting}>
            {submitting ? "Submitting…" : "Submit inward payment"}
          </button>
        </div>
      </form>

      {created && (
        <div className="card">
          <h3>MT103 generated</h3>
          <p>
            <span className={`badge ${created.payment.status === "RETURNED" ? "badge-error" : "badge-warning"}`}>{created.payment.status.replace(/_/g, " ")}</span>{" "}
            {created.message}
          </p>
          <pre className="mono-box">{created.payment.mt103_text}</pre>
        </div>
      )}
    </div>
  );
}
