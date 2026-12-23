import { useEffect, useState } from "react";
import { approvePayment, escalatePayment, getApprovalDetail, getPendingApprovals, rejectPayment } from "../../api/approvalApi";
import { getComplianceDetail, getDecisionCodes, invalidateComplianceDetail } from "../../api/complianceApi";
import ComplianceDetail, { CASE_BADGE, caseLabel } from "../../components/Compliance/ComplianceDetail";
import { getDocumentDownloadUrl, getJobDocuments } from "../../api/documentsApi";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";
import Field from "../../components/Field/Field";

function formatBytes(bytes) {
  if (!bytes && bytes !== 0) return "—";
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

// AI document-match verification is advisory only — a head start for the reviewer, never a
// gate on approve/reject. Score badge color: green = good match, yellow = weak match, red =
// poor/no match; gray covers PENDING/FAILED/SKIPPED where there's no score to color by.
function scoreBadgeClass(score) {
  if (score === null || score === undefined) return "badge-neutral";
  if (score >= 70) return "badge-success";
  if (score >= 40) return "badge-warning";
  return "badge-error";
}

function AiVerificationInfo({ doc }) {
  if (doc.ai_verification_status === "PENDING") {
    return <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" }}>AI match check running…</div>;
  }
  if (doc.ai_verification_status === "SKIPPED") {
    return <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" }}>AI match check: unsupported file type (images and PDFs only).</div>;
  }
  if (doc.ai_verification_status === "FAILED") {
    return <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" }}>AI match check unavailable.</div>;
  }
  return (
    <div style={{ marginTop: 4 }}>
      <span className={`badge ${scoreBadgeClass(doc.ai_match_score)}`}>AI match: {doc.ai_match_score}%</span>
      {(doc.ai_extracted_beneficiary_name || doc.ai_extracted_amount) && (
        <div style={{ display: "flex", gap: 6, flexWrap: "wrap", marginTop: 4 }}>
          {doc.ai_extracted_beneficiary_name && (
            <div style={{ border: "1px solid var(--color-border)", borderRadius: "var(--radius-sm, 6px)", padding: "2px 8px", fontSize: "var(--font-size-xs)" }}>
              <span style={{ color: "var(--color-text-light)" }}>Beneficiary on document: </span>
              <strong>{doc.ai_extracted_beneficiary_name}</strong>
            </div>
          )}
          {doc.ai_extracted_amount && (
            <div style={{ border: "1px solid var(--color-border)", borderRadius: "var(--radius-sm, 6px)", padding: "2px 8px", fontSize: "var(--font-size-xs)" }}>
              <span style={{ color: "var(--color-text-light)" }}>Amount on document: </span>
              <strong>{doc.ai_extracted_amount}</strong>
            </div>
          )}
        </div>
      )}
      {doc.ai_match_reasoning && (
        <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)", marginTop: 2 }}>{doc.ai_match_reasoning}</div>
      )}
      {doc.ai_fabrication_note && (
        <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)", fontStyle: "italic", marginTop: 2 }}>{doc.ai_fabrication_note}</div>
      )}
    </div>
  );
}

export default function PendingApprovals() {
  const [approvals, setApprovals] = useState([]);
  const [rejectingId, setRejectingId] = useState(null);
  const [reason, setReason] = useState("");
  const [expandedJobId, setExpandedJobId] = useState(null);
  const [details, setDetails] = useState({}); // jobId -> { job, rows }
  const [documents, setDocuments] = useState({}); // jobId -> []
  const [compliance, setCompliance] = useState({}); // jobId -> screening evidence (flagged payments only)
  const [loadingDetail, setLoadingDetail] = useState(false);
  // Decision form for a flagged payment: { approvalId, type: "approve" | "reject" | "escalate" }
  const [action, setAction] = useState(null);
  const [decisionCode, setDecisionCode] = useState("");
  const [explanation, setExplanation] = useState("");
  const [codes, setCodes] = useState([]);
  const [busy, setBusy] = useState(false);
  const { showToast } = useToast();

  useEffect(() => {
    getDecisionCodes().then(setCodes).catch(() => setCodes([]));
  }, []);

  const openAction = (approvalId, type, jobId) => {
    setAction({ approvalId, type, jobId });
    setDecisionCode("");
    setExplanation("");
    if (expandedJobId !== jobId) toggleDetails(jobId, true);
  };

  const submitAction = async () => {
    setBusy(true);
    try {
      let result;
      if (action.type === "approve") result = await approvePayment(action.approvalId, { decision_code: decisionCode, explanation });
      else if (action.type === "reject") result = await rejectPayment(action.approvalId, explanation, decisionCode);
      else result = await escalatePayment(action.approvalId, explanation);
      showToast(result.message, result.success ? "success" : "error");
      const jobId = action.jobId;
      invalidateComplianceDetail(jobId);
      setCompliance((c) => { const n = { ...c }; delete n[jobId]; return n; }); // case status changed
      setAction(null);
      load();
    } catch (err) {
      showToast(getErrorMessage(err, "Action failed."), "error");
    } finally {
      setBusy(false);
    }
  };

  // Everything a card's "View details" needs, fetched in parallel (the screening evidence used to be
  // a second request that only started after the panel opened).
  const fetchDetail = async (jobId, flagged) => {
    const [detail, docs, comp] = await Promise.all([
      getApprovalDetail(jobId),
      getJobDocuments(jobId).catch(() => []),
      flagged ? getComplianceDetail(jobId).catch(() => null) : Promise.resolve(null),
    ]);
    setDetails((d) => ({ ...d, [jobId]: detail }));
    setDocuments((d) => ({ ...d, [jobId]: docs }));
    if (comp) setCompliance((c) => ({ ...c, [jobId]: comp }));
  };

  const load = () =>
    getPendingApprovals()
      .then((list) => {
        setApprovals(list);
        // Warm the first few cards in the background so opening one is instant.
        list.slice(0, 6).forEach((a) => fetchDetail(a.job_id, a.compliance_status !== "CLEAR").catch(() => {}));
      })
      .catch(() => setApprovals([]));

  useEffect(() => {
    load();
  }, []);

  const toggleDetails = async (jobId, flagged) => {
    if (expandedJobId === jobId) {
      // Hiding the details also closes any decision form belonging to this payment.
      const approvalId = approvals.find((x) => x.job_id === jobId)?.approval_id;
      if (action?.jobId === jobId) setAction(null);
      if (rejectingId === approvalId) setRejectingId(null);
      setExpandedJobId(null);
      return;
    }
    setExpandedJobId(jobId);
    if (details[jobId] && (!flagged || compliance[jobId])) {
      return;
    }
    setLoadingDetail(true);
    try {
      await fetchDetail(jobId, flagged);
    } catch {
      showToast("Could not load payment details.", "error");
      setExpandedJobId(null);
    } finally {
      setLoadingDetail(false);
    }
  };

  const handleApprove = async (approvalId) => {
    try {
      const result = await approvePayment(approvalId);
      showToast(result.message, result.success ? "success" : "error");
      load();
    } catch (err) {
      showToast(getErrorMessage(err, "Approval failed."), "error");
    }
  };

  const handleReject = async (approvalId) => {
    try {
      const result = await rejectPayment(approvalId, reason || "Rejected by RM.");
      showToast(result.message, result.success ? "success" : "error");
      setRejectingId(null);
      setReason("");
      load();
    } catch (err) {
      showToast(getErrorMessage(err, "Rejection failed."), "error");
    }
  };

  return (
    <div className="page">
      <h1>Pending approvals</h1>
      {approvals.map((a) => (
        <div className="card" key={a.approval_id}>
          <div className="flex-between">
            <div>
              <strong>{a.username}</strong> — {a.total_amount} {a.currency} across {a.row_count} row(s)
              {a.compliance_status !== "CLEAR" && (
                <span className={`badge ${a.compliance_status === "ESCALATED" ? CASE_BADGE.ESCALATED : CASE_BADGE.OPEN}`} style={{ marginLeft: 8 }}>
                  {a.compliance_status === "ESCALATED" ? caseLabel("ESCALATED") : `Compliance flag · score ${a.top_score}`}
                </span>
              )}
              <div style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" }}>
                Requested {new Date(a.requested_at).toLocaleString()} · Expires {new Date(a.expires_at).toLocaleString()}
              </div>
            </div>
            <div className="row-actions">
              <button className="btn btn-secondary btn-sm" onClick={() => toggleDetails(a.job_id, a.compliance_status !== "CLEAR")}>
                {expandedJobId === a.job_id ? "Hide details" : "View details"}
              </button>
              {a.compliance_status === "ESCALATED" ? (
                <span className="compliance-meta">Pending Security Team decision</span>
              ) : a.compliance_status === "FLAGGED" ? (
                <>
                  <button className="btn btn-primary btn-sm" onClick={() => openAction(a.approval_id, "approve", a.job_id)}>
                    Approve
                  </button>
                  <button className="btn btn-danger btn-sm" onClick={() => openAction(a.approval_id, "reject", a.job_id)}>
                    Reject
                  </button>
                  <button className="btn btn-secondary btn-sm" onClick={() => openAction(a.approval_id, "escalate", a.job_id)}>
                    Escalate
                  </button>
                </>
              ) : (
                <>
                  <button className="btn btn-primary btn-sm" onClick={() => handleApprove(a.approval_id)}>
                    Approve
                  </button>
                  <button className="btn btn-danger btn-sm" onClick={() => setRejectingId(a.approval_id)}>
                    Reject
                  </button>
                </>
              )}
            </div>
          </div>

          {expandedJobId === a.job_id && (
            <div className="detail-panel" style={{ marginTop: 16 }}>
              {loadingDetail && !details[a.job_id] ? (
                <p style={{ color: "var(--color-text-light)" }}>Loading details…</p>
              ) : (
                <>
                  {a.compliance_status !== "CLEAR" && (
                    <>
                      <h4 style={{ marginBottom: 8 }}>Compliance screening</h4>
                      <ComplianceDetail jobId={a.job_id} data={compliance[a.job_id]} />
                    </>
                  )}
                  <h4 style={{ margin: a.compliance_status !== "CLEAR" ? "16px 0 8px" : "0 0 8px" }}>Beneficiaries</h4>
                  <div className="table-wrap">
                    <table className="data-table">
                      <thead>
                        <tr>
                          <th>Beneficiary</th>
                          <th>IBAN</th>
                          <th>BIC</th>
                          <th>Currency</th>
                          <th>Amount</th>
                          <th>Country</th>
                          <th>Purpose</th>
                        </tr>
                      </thead>
                      <tbody>
                        {(details[a.job_id]?.rows || []).map((r) => (
                          <tr key={r.row_index}>
                            <td>{r.beneficiary_name}</td>
                            <td>{r.iban || "—"}</td>
                            <td>{r.bic || "—"}</td>
                            <td>{r.currency}</td>
                            <td>{r.amount}</td>
                            <td>{r.country_code || "—"}</td>
                            <td>{r.purpose_code || "—"}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>

                  <h4 style={{ margin: "16px 0 8px" }}>Supporting documents</h4>
                  {(documents[a.job_id] || []).length === 0 ? (
                    <p style={{ color: "var(--color-text-light)" }}>No documents attached.</p>
                  ) : (
                    <ul style={{ listStyle: "none", padding: 0, margin: 0 }}>
                      {documents[a.job_id].map((d) => (
                        <li key={d.id} style={{ padding: "8px 0", borderBottom: "1px solid var(--color-border)" }}>
                          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                            <span>
                              {d.file_name} <span style={{ color: "var(--color-text-light)", fontSize: "var(--font-size-xs)" }}>({formatBytes(d.file_size)})</span>
                            </span>
                            <a className="btn btn-secondary btn-sm" href={getDocumentDownloadUrl(d.id)} target="_blank" rel="noreferrer">
                              Download
                            </a>
                          </div>
                          <AiVerificationInfo doc={d} />
                        </li>
                      ))}
                    </ul>
                  )}
                </>
              )}
            </div>
          )}

          {action?.approvalId === a.approval_id && (
            <div className="decision-form">
              <strong>
                {action.type === "approve" && "Approve this flagged payment"}
                {action.type === "reject" && "Reject this flagged payment"}
                {action.type === "escalate" && "Escalate to the Security Team"}
              </strong>
              {action.type !== "escalate" && (
                <Field label="Decision reason code">
                  <select value={decisionCode} onChange={(e) => setDecisionCode(e.target.value)}>
                    <option value="">Select a reason…</option>
                    {codes
                      .filter((c) => c.outcome === action.type.toUpperCase())
                      .map((c) => (
                        <option key={c.code} value={c.code}>
                          {c.code} · {c.label}
                        </option>
                      ))}
                  </select>
                  {codes.find((c) => c.code === decisionCode)?.guidance && (
                    <div className="compliance-meta">{codes.find((c) => c.code === decisionCode).guidance}</div>
                  )}
                </Field>
              )}
              <Field label={action.type === "escalate" ? "Escalation note" : "Explanation (min. 10 characters)"}>
                <textarea
                  rows={3}
                  value={explanation}
                  onChange={(e) => setExplanation(e.target.value)}
                  placeholder={action.type === "escalate" ? "Why does this need a further security check?" : "Record your reasoning for the audit trail."}
                />
              </Field>
              <div className="row-actions">
                <button
                  className={`btn ${action.type === "reject" ? "btn-danger" : "btn-primary"}`}
                  disabled={busy || explanation.trim().length < (action.type === "escalate" ? 5 : 10) || (action.type !== "escalate" && !decisionCode)}
                  onClick={submitAction}
                >
                  {busy ? "Saving…" : action.type === "approve" ? "Confirm approve" : action.type === "reject" ? "Confirm reject" : "Confirm escalate"}
                </button>
                <button className="btn btn-secondary" disabled={busy} onClick={() => setAction(null)}>
                  Cancel
                </button>
              </div>
            </div>
          )}

          {rejectingId === a.approval_id && (
            <div className="reject-row">
              <Field label="Rejection reason" style={{ flex: 1, marginBottom: 0 }}>
                <input
                  placeholder="Why is this payment being rejected?"
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  autoFocus
                />
              </Field>
              <button className="btn btn-danger" onClick={() => handleReject(a.approval_id)}>
                Confirm reject
              </button>
              <button className="btn btn-secondary" onClick={() => setRejectingId(null)}>
                Cancel
              </button>
            </div>
          )}
        </div>
      ))}
      {approvals.length === 0 && <div className="card">No payments awaiting approval.</div>}
    </div>
  );
}
