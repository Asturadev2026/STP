import { useEffect, useState } from "react";
import { buildCoverMessage, getAwaitingCover, getInwardPayments, sendCoverMessage } from "../../api/inwardApi";
import { usePagination } from "../../components/Pagination/Pagination";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";

export default function CoverSimulator() {
  const [payments, setPayments] = useState([]);
  const [selected, setSelected] = useState([]);
  const [editor, setEditor] = useState(null); // { type, text, ids }
  const [results, setResults] = useState([]);
  const [busy, setBusy] = useState(false);
  const { showToast } = useToast();

  const [returned, setReturned] = useState([]);
  const load = () => {
    getAwaitingCover().then(setPayments).catch(() => setPayments([]));
    getInwardPayments("RETURNED").then(setReturned).catch(() => setReturned([]));
  };
  useEffect(() => {
    load();
  }, []);

  const { pageItems, pagination } = usePagination(payments);

  const toggle = (id) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  const openEditor = async (type, ids) => {
    try {
      const { message_text } = await buildCoverMessage(type, ids);
      setEditor({ type, text: message_text, ids });
      setResults([]);
    } catch (err) {
      showToast(getErrorMessage(err, "Could not build the message."), "error");
    }
  };

  const send = async () => {
    setBusy(true);
    try {
      const res = await sendCoverMessage(editor.type, editor.text);
      setResults(res.results);
      setEditor(null);
      setSelected([]);
      showToast(res.message, "success");
      load();
    } catch (err) {
      showToast(getErrorMessage(err, "Could not send the message."), "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="page">
      <h1>Correspondent Bank Simulator</h1>
      <p style={{ color: "var(--color-text-light)", marginBottom: 16 }}>
        Acts as the partner bank. Pick a payment that is awaiting cover and send an MT910 for it, or tick several (same currency)
        and send one MT942 statement that covers them all. Messages are pre-filled and editable — change the amount, currency or
        value date to create a mismatch.
      </p>

      <div className="card">
        <div className="flex-between" style={{ marginBottom: 12 }}>
          <h3 style={{ margin: 0 }}>Payments awaiting cover</h3>
          <button className="btn btn-primary btn-sm" disabled={selected.length === 0} onClick={() => openEditor("MT942", selected)}>
            Send MT942 for selected ({selected.length})
          </button>
        </div>
        {payments.length === 0 ? (
          <p style={{ color: "var(--color-text-light)" }}>No payments are waiting for cover. Submit one on the Submit Inward Payment page.</p>
        ) : (
          <>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th></th>
                    <th>Reference</th>
                    <th>Value date</th>
                    <th>Beneficiary</th>
                    <th>Amount</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {pageItems.map((p) => (
                    <tr key={p.id}>
                      <td>
                        <input type="checkbox" aria-label={`Select ${p.reference}`} checked={selected.includes(p.id)} onChange={() => toggle(p.id)} />
                      </td>
                      <td className="nowrap">{p.reference}</td>
                      <td className="nowrap">{p.value_date}</td>
                      <td>{p.beneficiary_name}</td>
                      <td className="nowrap">
                        {p.amount.toFixed(2)} {p.currency}
                      </td>
                      <td className="actions-cell">
                        <div className="row-actions">
                          <button className="btn btn-secondary btn-sm" onClick={() => openEditor("MT910", [p.id])}>
                            Send MT910
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {pagination}
          </>
        )}
      </div>

      {returned.length > 0 && (
        <div className="card">
          <h3>Returned by beneficiary bank</h3>
          <p style={{ color: "var(--color-text-light)", marginBottom: 12 }}>
            MT103s sent to an account number that does not exist at the receiving bank. They are bounced back to the sender and never
            reach the bank's Payment Team.
          </p>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Reference</th>
                  <th>Account sent to</th>
                  <th>Beneficiary</th>
                  <th>Amount</th>
                  <th>Reason</th>
                </tr>
              </thead>
              <tbody>
                {returned.map((p) => (
                  <tr key={p.id}>
                    <td className="nowrap">{p.reference}</td>
                    <td className="nowrap">{p.beneficiary_account}</td>
                    <td>{p.beneficiary_name}</td>
                    <td className="nowrap">
                      {p.amount.toFixed(2)} {p.currency}
                    </td>
                    <td>
                      <span className="badge badge-error">RETURNED</span> Account not found
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {editor && (
        <div className="card">
          <h3>{editor.type} message (editable)</h3>
          <textarea
            className="mono-box mono-edit"
            aria-label={`${editor.type} message text`}
            value={editor.text}
            onChange={(e) => setEditor({ ...editor, text: e.target.value })}
            rows={editor.type === "MT942" ? 14 : 9}
          />
          <div className="row-actions" style={{ marginTop: 12 }}>
            <button className="btn btn-primary" disabled={busy} onClick={send}>
              {busy ? "Sending…" : `Send ${editor.type}`}
            </button>
            <button className="btn btn-secondary" disabled={busy} onClick={() => setEditor(null)}>
              Cancel
            </button>
          </div>
        </div>
      )}

      {results.length > 0 && (
        <div className="card">
          <h3>Result</h3>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Reference</th>
                  <th>Outcome</th>
                  <th>Status</th>
                  <th>Details</th>
                </tr>
              </thead>
              <tbody>
                {results.map((r, i) => (
                  <tr key={i}>
                    <td className="nowrap">{r.reference}</td>
                    <td>
                      <span className={`badge ${r.outcome === "MATCHED" ? "badge-success" : "badge-warning"}`}>{r.outcome.replace(/_/g, " ")}</span>
                    </td>
                    <td>{r.payment_status ? r.payment_status.replace(/_/g, " ") : "—"}</td>
                    <td>{r.message}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}
