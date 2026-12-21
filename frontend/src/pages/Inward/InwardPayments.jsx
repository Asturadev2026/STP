import { Fragment, useEffect, useState } from "react";
import { approveInward, getInwardPayment, getInwardPayments, rejectInward } from "../../api/inwardApi";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";
import { useAuth } from "../../context/AuthContext";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";
import { statusLabel } from "../../utils/format";

const STATUS_BADGE = {
  AWAITING_COVER: "badge-neutral",
  COVER_SIGHTED: "badge-warning",
  PENDING_REVIEW: "badge-warning",
  CREDITED: "badge-success",
  REJECTED: "badge-error",
};

function DetailPanel({ detail, canDecide, onDecided }) {
  const { payment, cover, events } = detail;
  const [rejecting, setRejecting] = useState(false);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const { showToast } = useToast();
  const pending = payment.status === "PENDING_REVIEW";

  const act = async (fn, fallback) => {
    setBusy(true);
    try {
      const res = await fn();
      showToast(res.message, res.success ? "success" : "error");
      onDecided();
    } catch (err) {
      showToast(getErrorMessage(err, fallback), "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="detail-panel">
      <div className="compare-grid">
        <div>
          <h4>MT103 (customer credit transfer)</h4>
          <pre className="mono-box">{payment.mt103_text}</pre>
        </div>
        <div>
          <h4>Cover from partner bank {cover ? `(${cover.message_type})` : ""}</h4>
          {cover ? (
            <pre className="mono-box">{cover.raw_text}</pre>
          ) : (
            <p style={{ color: "var(--color-text-light)" }}>No cover received yet.</p>
          )}
        </div>
      </div>

      {payment.checks.length > 0 && (
        <>
          <h4 style={{ margin: "16px 0 8px" }}>Checks</h4>
          <ul className="check-list">
            {payment.checks.map((c) => (
              <li key={c.check} className={c.passed ? "check-pass" : "check-fail"}>
                <strong>{c.passed ? "✓" : "✗"} {c.check}:</strong> {c.detail}
              </li>
            ))}
          </ul>
        </>
      )}

      {payment.name_score !== null && payment.name_score !== undefined && (
        <>
          <h4 style={{ margin: "16px 0 8px" }}>
            Name match: <span className={`badge ${payment.name_score >= 90 ? "badge-success" : "badge-error"}`}>{payment.name_score}</span>
          </h4>
          <ul className="check-list">
            {payment.name_reasons.map((r, i) => (
              <li key={i}>{r}</li>
            ))}
          </ul>
        </>
      )}

      {payment.status === "CREDITED" && (
        <p style={{ marginTop: 16 }}>
          Credited to <strong>{payment.credited_account_id}</strong> · posting <strong>{payment.posting_ref}</strong>
          {payment.decided_by ? ` · approved by ${payment.decided_by}` : " · automatically"}
        </p>
      )}
      {payment.status === "REJECTED" && (
        <p style={{ marginTop: 16 }}>
          Rejected by <strong>{payment.decided_by}</strong>: {payment.rejection_reason}
        </p>
      )}

      <h4 style={{ margin: "16px 0 8px" }}>Timeline</h4>
      <ul className="timeline">
        {events.map((e, i) => (
          <li key={i}>
            <div>
              <strong>{statusLabel(e.event_name).replace(/^Mt(103|910|942)/, "MT$1")}</strong> <span className="timeline-meta">· {e.actor} · {new Date(e.created_at).toLocaleString()}</span>
            </div>
            {e.details && <div className="wrap-anywhere" style={{ color: "var(--color-text-light)" }}>{e.details}</div>}
          </li>
        ))}
      </ul>

      {canDecide && pending && (
        <div className="reject-row" style={{ flexWrap: "wrap" }}>
          <button className="btn btn-primary" disabled={busy} onClick={() => act(() => approveInward(payment.id), "Approval failed.")}>
            Approve &amp; credit
          </button>
          {!rejecting ? (
            <button className="btn btn-danger" disabled={busy} onClick={() => setRejecting(true)}>
              Reject
            </button>
          ) : (
            <>
              <Field label="Rejection reason">
                <input value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Required" />
              </Field>
              <button
                className="btn btn-danger"
                disabled={busy || !reason.trim()}
                onClick={() => act(() => rejectInward(payment.id, reason), "Rejection failed.")}
              >
                Confirm reject
              </button>
              <button className="btn btn-secondary" disabled={busy} onClick={() => { setRejecting(false); setReason(""); }}>
                Cancel
              </button>
            </>
          )}
        </div>
      )}
    </div>
  );
}

export default function InwardPayments() {
  const { user } = useAuth();
  const canDecide = user?.role === "PAYMENT_TEAM";
  const [tab, setTab] = useState("all");
  const [items, setItems] = useState([]);
  const [expandedId, setExpandedId] = useState(null);
  const [detail, setDetail] = useState(null);
  const [loading, setLoading] = useState(true);
  const { showToast } = useToast();

  const load = () =>
    getInwardPayments(tab === "pending" ? "PENDING_REVIEW" : "")
      .then(setItems)
      .catch(() => setItems([]))
      .finally(() => setLoading(false));

  useEffect(() => {
    setExpandedId(null);
    setDetail(null);
    setItems([]);
    setLoading(true);
    load();
  }, [tab]);

  const { pageItems, pagination } = usePagination(items);

  const toggle = async (id) => {
    if (expandedId === id) {
      setExpandedId(null);
      setDetail(null);
      return;
    }
    setExpandedId(id);
    setDetail(null);
    try {
      setDetail(await getInwardPayment(id));
    } catch {
      showToast("Could not load payment details.", "error");
      setExpandedId(null);
    }
  };

  const decided = () => {
    setExpandedId(null);
    setDetail(null);
    load();
  };

  return (
    <div className="page">
      <h1>Inward Remittances</h1>

      <div className="row-actions" style={{ marginBottom: 16 }}>
        <button className={`btn ${tab === "all" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("all")}>
          Inward Remittance
        </button>
        <button className={`btn ${tab === "pending" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("pending")}>
          Pending Inward Remittance
        </button>
      </div>

      <div className="card">
        {loading ? (
          <p style={{ color: "var(--color-text-light)" }}>Loading…</p>
        ) : items.length === 0 ? (
          <p style={{ color: "var(--color-text-light)" }}>
            {tab === "pending" ? "Nothing is waiting for review." : "No inward payments yet."}
          </p>
        ) : (
          <>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Reference</th>
                    <th>Value date</th>
                    <th>Sender</th>
                    <th>Beneficiary</th>
                    <th>Amount</th>
                    <th>Name score</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {pageItems.map((p) => (
                    <Fragment key={p.id}>
                      <tr>
                        <td className="nowrap">{p.reference}</td>
                        <td className="nowrap">{p.value_date}</td>
                        <td>{p.sender_name}</td>
                        <td>{p.beneficiary_name}</td>
                        <td className="nowrap">
                          {p.amount.toFixed(2)} {p.currency}
                        </td>
                        <td>{p.name_score ?? "—"}</td>
                        <td>
                          <span className={`badge ${STATUS_BADGE[p.status] || "badge-neutral"}`}>{statusLabel(p.status)}</span>
                        </td>
                        <td className="actions-cell">
                          <div className="row-actions">
                            <button className="btn btn-secondary btn-sm" onClick={() => toggle(p.id)}>
                              {expandedId === p.id ? "Hide" : canDecide && p.status === "PENDING_REVIEW" ? "Review" : "View"}
                            </button>
                          </div>
                        </td>
                      </tr>
                      {expandedId === p.id && (
                        <tr>
                          <td colSpan={8}>
                            {detail ? (
                              <DetailPanel detail={detail} canDecide={canDecide} onDecided={decided} />
                            ) : (
                              <p style={{ color: "var(--color-text-light)" }}>Loading details…</p>
                            )}
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  ))}
                </tbody>
              </table>
            </div>
            {pagination}
          </>
        )}
      </div>
    </div>
  );
}
