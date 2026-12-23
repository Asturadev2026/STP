import { useEffect, useState } from "react";
import { getComplianceDetail } from "../../api/complianceApi";

const BAND_BADGE = { LOW: "badge-success", MEDIUM: "badge-warning", HIGH: "badge-error" };
const SEVERITY_BADGE = { LOW: "badge-neutral", MEDIUM: "badge-warning", HIGH: "badge-error" };
const WC_LABEL = { NO_MATCH: "No match", POTENTIAL_MATCH: "Potential match", CONFIRMED_MATCH: "Confirmed match" };
const WC_BADGE = { NO_MATCH: "badge-success", POTENTIAL_MATCH: "badge-warning", CONFIRMED_MATCH: "badge-error" };
const CASE_BADGE = { OPEN: "badge-warning", ESCALATED: "badge-error", APPROVED: "badge-success", REJECTED: "badge-neutral" };

export const caseLabel = (s) => (s === "ESCALATED" ? "Escalated to Security Team" : s.charAt(0) + s.slice(1).toLowerCase());
export { CASE_BADGE };

/** Full screening evidence for one payment: the case, then each beneficiary row with its AML
 *  rules and any watchlist matches. Used by both Pending Approvals and the Compliance page. */
export default function ComplianceDetail({ jobId, data: preloaded }) {
  const [fetched, setFetched] = useState(null);
  const data = preloaded || fetched;
  const [error, setError] = useState(false);

  useEffect(() => {
    if (preloaded) return undefined;
    let live = true;
    getComplianceDetail(jobId)
      .then((d) => live && setFetched(d))
      .catch(() => live && setError(true));
    return () => {
      live = false;
    };
  }, [jobId, preloaded]);

  if (error) return <p style={{ color: "var(--color-text-light)" }}>Could not load the compliance details.</p>;
  if (!data) return <p style={{ color: "var(--color-text-light)" }}>Loading compliance details…</p>;

  const c = data.case;
  return (
    <div>
      {c && (
        <div className="compliance-summary">
          <span className={`badge ${CASE_BADGE[c.status] || "badge-neutral"}`}>{caseLabel(c.status)}</span>
          <span>
            {c.flagged_rows} of {data.rows.length} row(s) flagged · highest risk score {c.top_score}
            {c.wc_hits > 0 && ` · ${c.wc_hits} watchlist hit(s)`}
          </span>
        </div>
      )}
      {c?.escalated_at && (
        <p className="compliance-note">
          Escalated by <strong>{c.escalated_by_name}</strong> on {new Date(c.escalated_at).toLocaleString()}: “{c.escalation_note}”
        </p>
      )}
      {c?.decided_at && (
        <p className="compliance-note">
          {c.status === "APPROVED" ? "Approved" : "Rejected"} by <strong>{c.decided_by_name}</strong> on{" "}
          {new Date(c.decided_at).toLocaleString()} ({c.decision_code}): “{c.decision_reason}”
        </p>
      )}

      {data.rows.map((r) => {
        const flagged = r.aml_status !== "CLEAR" || r.wc_status !== "NO_MATCH";
        return (
          <div className={`compliance-row ${flagged ? "flagged" : ""}`} key={r.row_index}>
            <div className="flex-between">
              <div>
                <strong>{r.screened_name}</strong>
                <span className="compliance-meta">
                  {" "}
                  {r.screened_country || "no country"} · {Number(r.amount).toLocaleString(undefined, { minimumFractionDigits: 2 })} {r.currency}
                </span>
              </div>
              <div className="row-actions">
                <span className={`badge ${BAND_BADGE[r.aml_band]}`}>
                  AML {r.aml_band} · {r.aml_score}
                </span>
                <span className={`badge ${WC_BADGE[r.wc_status]}`}>Watchlist: {WC_LABEL[r.wc_status]}</span>
              </div>
            </div>

            {r.triggered.length === 0 ? (
              <p className="compliance-meta" style={{ margin: "8px 0 0" }}>No AML rules triggered.</p>
            ) : (
              <ul className="compliance-list">
                {r.triggered.map((t, i) => (
                  <li key={i}>
                    <span className={`badge ${SEVERITY_BADGE[t.severity] || "badge-neutral"}`}>{t.severity}</span>{" "}
                    <strong>{t.rule_name}</strong> <span className="compliance-meta">({t.rule_code}, +{t.score})</span>
                    <div className="compliance-meta">{t.detail}</div>
                    {t.regulation && <div className="compliance-meta">Reference: {t.regulation}</div>}
                  </li>
                ))}
              </ul>
            )}

            {r.wc_matches.length > 0 && (
              <div style={{ marginTop: 8 }}>
                <div className="compliance-meta" style={{ fontWeight: 600 }}>
                  Watchlist matches
                </div>
                <div className="table-wrap">
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Listed as</th>
                        <th>Category</th>
                        <th>List</th>
                        <th>Country</th>
                        <th>Match</th>
                        <th>Detail</th>
                      </tr>
                    </thead>
                    <tbody>
                      {r.wc_matches.map((m) => (
                        <tr key={m.wc_ref}>
                          <td>
                            {m.name} <div className="compliance-meta">{m.wc_ref}</div>
                          </td>
                          <td>{m.category.replace(/_/g, " ")}</td>
                          <td>{m.list_source}</td>
                          <td>{m.country || "—"}</td>
                          <td className="nowrap">{m.score}%</td>
                          <td>
                            {m.summary}
                            {m.dob_or_reg && <div className="compliance-meta">{m.dob_or_reg}</div>}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
}
