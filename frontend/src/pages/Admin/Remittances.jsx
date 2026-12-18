import { Fragment, useEffect, useMemo, useState } from "react";
import { getRemittances } from "../../api/adminApi";
import { getApprovalDetail } from "../../api/approvalApi";
import { getAllDocuments, getDocumentDownloadUrl, getJobDocuments } from "../../api/documentsApi";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";
import { statusLabel } from "../../utils/format";

// Default view is successful remittances only — completed money movements are what
// "payment history" means day-to-day; failed/rejected/expired attempts are still visible
// via the Status filter (e.g. for reconciliation), just not shown by default.
const defaultFilters = { username: "", status: "SUCCESS", currency: "", amountFrom: "", amountTo: "", dateFrom: "", dateTo: "" };

const STATUS_BADGE = {
  SUCCESS: "badge-success",
  QUEUED: "badge-warning",
  FAILED: "badge-error",
  REJECTED: "badge-error",
  EXPIRED: "badge-error",
};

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

export default function Remittances() {
  const [tab, setTab] = useState("payments");
  const [items, setItems] = useState([]);
  const [filters, setFilters] = useState(defaultFilters);
  const [documents, setDocuments] = useState([]);
  const [documentsLoaded, setDocumentsLoaded] = useState(false);
  const [expandedRowId, setExpandedRowId] = useState(null); // per ledger row, not per job — a job with several rows has several ledger rows sharing one job_id
  const [jobDetails, setJobDetails] = useState({}); // jobId -> { job, rows }
  const [jobDocuments, setJobDocuments] = useState({}); // jobId -> []
  const [loadingDetail, setLoadingDetail] = useState(false);

  useEffect(() => {
    getRemittances().then(setItems).catch(() => setItems([]));
  }, []);

  const toggleDetails = async (rowId, jobId) => {
    if (expandedRowId === rowId) {
      setExpandedRowId(null);
      return;
    }
    setExpandedRowId(rowId);
    if (jobDetails[jobId]) {
      return;
    }
    setLoadingDetail(true);
    try {
      const [detail, docs] = await Promise.all([
        getApprovalDetail(jobId),
        getJobDocuments(jobId).catch(() => []),
      ]);
      setJobDetails((d) => ({ ...d, [jobId]: detail }));
      setJobDocuments((d) => ({ ...d, [jobId]: docs }));
    } catch {
      setExpandedRowId(null);
    } finally {
      setLoadingDetail(false);
    }
  };

  useEffect(() => {
    if (tab === "documents" && !documentsLoaded) {
      getAllDocuments()
        .then((data) => {
          setDocuments(data);
          setDocumentsLoaded(true);
        })
        .catch(() => setDocuments([]));
    }
  }, [tab, documentsLoaded]);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));
  const resetFilters = () => setFilters(defaultFilters);

  const filtered = useMemo(() => {
    return items.filter((r) => {
      if (filters.username && !r.username.toLowerCase().includes(filters.username.toLowerCase())) return false;
      if (filters.status && r.status !== filters.status) return false;
      if (filters.currency && r.currency !== filters.currency) return false;
      if (filters.amountFrom && r.amount < Number(filters.amountFrom)) return false;
      if (filters.amountTo && r.amount > Number(filters.amountTo)) return false;
      if (filters.dateFrom && new Date(r.attempted_at) < new Date(filters.dateFrom)) return false;
      if (filters.dateTo && new Date(r.attempted_at) > new Date(`${filters.dateTo}T23:59:59`)) return false;
      return true;
    });
  }, [items, filters]);

  const { pageItems: pagedItems, pagination: itemsPagination } = usePagination(filtered);
  const { pageItems: pagedDocs, pagination: docsPagination } = usePagination(documents);

  const currencies = useMemo(() => [...new Set(items.map((r) => r.currency))], [items]);

  return (
    <div className="page">
      <h1>Payment History</h1>

      <div className="row-actions" style={{ marginBottom: 16 }}>
        <button className={`btn ${tab === "payments" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("payments")}>
          Payments
        </button>
        <button className={`btn ${tab === "documents" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("documents")}>
          Documents
        </button>
      </div>

      {tab === "payments" && (
        <>
      <div className="card">
        <h3>Search &amp; Filter</h3>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(130px, 1fr))", gap: 16 }}>
          <Field label="Username">
            <input value={filters.username} onChange={updateFilter("username")} placeholder="Username" />
          </Field>
          <Field label="Status">
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All Statuses</option>
              <option value="SUCCESS">Success</option>
              <option value="FAILED">Failed</option>
              <option value="REJECTED">Rejected</option>
              <option value="EXPIRED">Expired</option>
              <option value="QUEUED">Awaiting processing</option>
            </select>
          </Field>
          <Field label="Currency">
            <select value={filters.currency} onChange={updateFilter("currency")}>
              <option value="">All</option>
              {currencies.map((c) => (
                <option key={c} value={c}>{c}</option>
              ))}
            </select>
          </Field>
          <Field label="Amount From">
            <input type="number" value={filters.amountFrom} onChange={updateFilter("amountFrom")} placeholder="Min amount" />
          </Field>
          <Field label="Amount To">
            <input type="number" value={filters.amountTo} onChange={updateFilter("amountTo")} placeholder="Max amount" />
          </Field>
          <Field label="Date From">
            <input type="date" value={filters.dateFrom} onChange={updateFilter("dateFrom")} />
          </Field>
          <Field label="Date To">
            <input type="date" value={filters.dateTo} onChange={updateFilter("dateTo")} />
          </Field>
        </div>
        <button className="btn btn-secondary" type="button" onClick={resetFilters}>Reset</button>
      </div>

      <div className="card">
        <h3>Payments ({filtered.length} total)</h3>
        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Date</th>
                <th>Job ID</th>
                <th>Username</th>
                <th>Beneficiary</th>
                <th>Status</th>
                <th>Amount</th>
                <th>Charges</th>
                <th>Remittance ID</th>
                <th>Rejection Reason</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {pagedItems.map((r) => (
                <Fragment key={r.id}>
                  <tr>
                    <td>{new Date(r.attempted_at).toLocaleString()}</td>
                    <td className="nowrap" title={r.job_id} style={{ fontFamily: "monospace", fontSize: "var(--font-size-xs)" }}>
                      {r.job_id.slice(0, 8)}…
                    </td>
                    <td>{r.username}</td>
                    <td>{r.beneficiary_name || "—"}</td>
                    <td>
                      <span className={`badge ${STATUS_BADGE[r.status] || "badge-neutral"}`}>{statusLabel(r.status)}</span>
                    </td>
                    <td className="nowrap">{r.amount} {r.currency}</td>
                    <td>{r.charges ?? "—"}</td>
                    <td className="wrap-anywhere">{r.settlement_reference || "—"}</td>
                    <td className="wrap-anywhere">{r.rejection_reason || "—"}</td>
                    <td>
                      <button className="btn btn-secondary btn-sm" onClick={() => toggleDetails(r.id, r.job_id)}>
                        {expandedRowId === r.id ? "Hide" : "View"}
                      </button>
                    </td>
                  </tr>
                  {expandedRowId === r.id && (
                    <tr>
                      <td colSpan={10}>
                        {loadingDetail && !jobDetails[r.job_id] ? (
                          <p style={{ color: "var(--color-text-light)" }}>Loading details…</p>
                        ) : (
                          <div className="detail-panel">
                            <h4 style={{ marginBottom: 8 }}>Beneficiaries — Job <span className="nowrap" style={{ fontFamily: "monospace" }}>{r.job_id}</span></h4>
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
                                  {(jobDetails[r.job_id]?.rows || []).map((row) => (
                                    <tr key={row.row_index}>
                                      <td>{row.beneficiary_name}</td>
                                      <td>{row.iban || "—"}</td>
                                      <td>{row.bic || "—"}</td>
                                      <td>{row.currency}</td>
                                      <td>{row.amount}</td>
                                      <td>{row.country_code || "—"}</td>
                                      <td>{row.purpose_code || "—"}</td>
                                    </tr>
                                  ))}
                                </tbody>
                              </table>
                            </div>
        {itemsPagination}

                            <h4 style={{ margin: "16px 0 8px" }}>Supporting documents</h4>
                            {(jobDocuments[r.job_id] || []).length === 0 ? (
                              <p style={{ color: "var(--color-text-light)" }}>No documents attached.</p>
                            ) : (
                              <ul style={{ listStyle: "none", padding: 0, margin: 0 }}>
                                {jobDocuments[r.job_id].map((d) => (
                                  <li key={d.id} style={{ padding: "8px 0", borderBottom: "1px solid var(--color-border)" }}>
                                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                                      <span>
                                        {d.file_name}{" "}
                                        <span style={{ color: "var(--color-text-light)", fontSize: "var(--font-size-xs)" }}>
                                          ({formatBytes(d.file_size)})
                                        </span>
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
                          </div>
                        )}
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
              {filtered.length === 0 && (
                <tr>
                  <td colSpan={10} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                    No remittances found.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
        </>
      )}

      {tab === "documents" && (
        <div className="card">
          <h3>Supporting documents ({documents.length} total)</h3>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Username</th>
                  <th>File</th>
                  <th>Size</th>
                  <th>Job Status</th>
                  <th>AI Match</th>
                  <th>Uploaded</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {pagedDocs.map((d) => (
                  <tr key={d.id}>
                    <td>{d.username}</td>
                    <td>{d.file_name}</td>
                    <td>{formatBytes(d.file_size)}</td>
                    <td>
                      <span className={`badge ${STATUS_BADGE[d.job_status] || "badge-neutral"}`}>{statusLabel(d.job_status)}</span>
                    </td>
                    <td>
                      {d.ai_verification_status === "COMPLETE" ? (
                        <span className={`badge ${scoreBadgeClass(d.ai_match_score)}`} title={d.ai_match_reasoning || ""}>
                          {d.ai_match_score}%
                        </span>
                      ) : (
                        <span style={{ fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" }}>
                          {d.ai_verification_status === "PENDING" ? "Running…" : d.ai_verification_status === "SKIPPED" ? "N/A" : "Unavailable"}
                        </span>
                      )}
                    </td>
                    <td className="nowrap">{new Date(d.uploaded_at).toLocaleString()}</td>
                    <td>
                      <a className="btn btn-secondary btn-sm" href={getDocumentDownloadUrl(d.id)} target="_blank" rel="noreferrer">
                        Download
                      </a>
                    </td>
                  </tr>
                ))}
                {documents.length === 0 && (
                  <tr>
                    <td colSpan={7} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                      No documents uploaded yet.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        {docsPagination}
        </div>
      )}
    </div>
  );
}
