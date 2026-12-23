import { Fragment, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getComplianceCases, getComplianceDetail, getComplianceStats } from "../../api/complianceApi";
import ComplianceDetail, { CASE_BADGE, caseLabel } from "../../components/Compliance/ComplianceDetail";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";

const FILTERS = [
  { value: "", label: "All cases" },
  { value: "OPEN", label: "Open" },
  { value: "ESCALATED", label: "Escalated" },
  { value: "APPROVED", label: "Approved" },
  { value: "REJECTED", label: "Rejected" },
];

export default function Compliance() {
  const [stats, setStats] = useState(null);
  const [cases, setCases] = useState([]);
  const [status, setStatus] = useState("");
  const [expanded, setExpanded] = useState(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    getComplianceStats().then(setStats).catch(() => setStats(null));
  }, []);
  useEffect(() => {
    setLoading(true);
    getComplianceCases(status)
      .then(setCases)
      .catch(() => setCases([]))
      .finally(() => setLoading(false));
  }, [status]);

  const { pageItems, pagination } = usePagination(cases);

  const cards = stats && [
    { label: "Open for decision", value: stats.open },
    { label: "Escalated", value: stats.escalated },
    { label: "Payments screened", value: stats.screened },
    { label: "Rows flagged", value: stats.flagged },
    { label: "Watchlist hits", value: stats.watchlist_hits },
  ];

  return (
    <div className="page">
      <h1>Compliance</h1>
      <p style={{ color: "var(--color-text-light)", marginBottom: 16 }}>
        Every payment is screened against the AML rules and the watchlist when the customer submits it. Flagged payments stay with you to
        approve, reject or escalate from <Link to="/approvals">Pending Approvals</Link>.
      </p>

      {cards && (
        <div className="card-grid" style={{ marginBottom: 16, gridTemplateColumns: "repeat(5, 1fr)" }}>
          {cards.map((c) => (
            <div className="card stat-card" key={c.label}>
              <div className="stat-value">{c.value}</div>
              <div>{c.label}</div>
            </div>
          ))}
        </div>
      )}

      <div className="card">
        <div className="flex-between" style={{ marginBottom: 12 }}>
          <h3 style={{ margin: 0 }}>Flagged payments</h3>
          <Field label="Status" style={{ marginBottom: 0, minWidth: 180 }}>
            <select value={status} onChange={(e) => setStatus(e.target.value)}>
              {FILTERS.map((f) => (
                <option key={f.value} value={f.value}>
                  {f.label}
                </option>
              ))}
            </select>
          </Field>
        </div>

        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Opened</th>
                <th>Customer</th>
                <th>Amount</th>
                <th>Flagged rows</th>
                <th>Top score</th>
                <th>Watchlist</th>
                <th>Case status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {pageItems.map((c) => (
                <Fragment key={c.job_id}>
                  <tr>
                    <td className="nowrap">{new Date(c.opened_at).toLocaleString()}</td>
                    <td>{c.username}</td>
                    <td className="nowrap">
                      {Number(c.total_amount).toLocaleString(undefined, { minimumFractionDigits: 2 })} {c.currency}
                    </td>
                    <td>
                      {c.flagged_rows} / {c.total_rows}
                    </td>
                    <td>{c.top_score}</td>
                    <td>{c.wc_hits > 0 ? <span className="badge badge-error">{c.wc_hits} hit(s)</span> : "—"}</td>
                    <td>
                      <span className={`badge ${CASE_BADGE[c.status] || "badge-neutral"}`}>{caseLabel(c.status)}</span>
                    </td>
                    <td className="actions-cell">
                      <div className="row-actions">
                        <button
                          className="btn btn-secondary btn-sm"
                          onMouseEnter={() => getComplianceDetail(c.job_id).catch(() => {})}
                          onClick={() => setExpanded(expanded === c.job_id ? null : c.job_id)}
                        >
                          {expanded === c.job_id ? "Hide" : "View"}
                        </button>
                      </div>
                    </td>
                  </tr>
                  {expanded === c.job_id && (
                    <tr>
                      <td colSpan={8}>
                        <div className="detail-panel">
                          <ComplianceDetail jobId={c.job_id} />
                        </div>
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
              {!loading && cases.length === 0 && (
                <tr>
                  <td colSpan={8} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                    No flagged payments.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
        {pagination}
      </div>
    </div>
  );
}
