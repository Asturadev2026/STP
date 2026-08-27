import { Fragment, useEffect, useMemo, useState } from "react";
import { getRemittances } from "../../api/adminApi";
import { getApprovalDetail } from "../../api/approvalApi";
import { getAllDocuments, getDocumentDownloadUrl, getJobDocuments } from "../../api/documentsApi";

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

export default function Remittances() {
  const [tab, setTab] = useState("payments");
  const [items, setItems] = useState([]);
  const [filters, setFilters] = useState(defaultFilters);
  const [documents, setDocuments] = useState([]);
  const [documentsLoaded, setDocumentsLoaded] = useState(false);
  const [expandedJobId, setExpandedJobId] = useState(null);
  const [jobDetails, setJobDetails] = useState({}); // jobId -> { job, rows }
  const [jobDocuments, setJobDocuments] = useState({}); // jobId -> []
  const [loadingDetail, setLoadingDetail] = useState(false);

  useEffect(() => {
    getRemittances().then(setItems).catch(() => setItems([]));
  }, []);

  const toggleDetails = async (jobId) => {
    if (expandedJobId === jobId) {
      setExpandedJobId(null);
      return;
    }
    setExpandedJobId(jobId);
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
      setExpandedJobId(null);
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
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(160px, 1fr))", gap: 16 }}>
          <div className="field">
            <label>Username</label>
            <input value={filters.username} onChange={updateFilter("username")} placeholder="Search username..." />
          </div>
          <div className="field">
            <label>Status</label>
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All Statuses</option>
              <option value="SUCCESS">Success</option>
              <option value="FAILED">Failed</option>
              <option value="REJECTED">Rejected</option>
              <option value="EXPIRED">Expired</option>
              <option value="QUEUED">Awaiting processing</option>
            </select>
          </div>
          <div className="field">
            <label>Currency</label>
            <select value={filters.currency} onChange={updateFilter("currency")}>
              <option value="">All Currencies</option>
              {currencies.map((c) => (
                <option key={c} value={c}>{c}</option>
              ))}
            </select>
          </div>
          <div className="field">
            <label>Amount From</label>
            <input type="number" value={filters.amountFrom} onChange={updateFilter("amountFrom")} placeholder="Min amount" />
          </div>
          <div className="field">
            <label>Amount To</label>
            <input type="number" value={filters.amountTo} onChange={updateFilter("amountTo")} placeholder="Max amount" />
          </div>
          <div className="field">
            <label>Date From</label>
            <input type="date" value={filters.dateFrom} onChange={updateFilter("dateFrom")} />
          </div>
          <div className="field">
            <label>Date To</label>
            <input type="date" value={filters.dateTo} onChange={updateFilter("dateTo")} />
          </div>
        </div>
        <button className="btn btn-secondary" type="button" onClick={resetFilters}>Reset</button>
      </div>

      <div className="card">
        <h3>Payments ({filtered.length} total)</h3>
        <div style={{ overflowX: "auto" }}>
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
              {filtered.map((r) => (
                <Fragment key={r.id}>
                  <tr>
                    <td>{new Date(r.attempted_at).toLocaleString()}</td>
                    <td title={r.job_id} style={{ fontFamily: "monospace", fontSize: "var(--font-size-xs)" }}>
                      {r.job_id.slice(0, 8)}…
                    </td>
                    <td>{r.username}</td>
                    <td>{r.beneficiary_name || "—"}</td>
                    <td>
                      <span className={`badge ${STATUS_BADGE[r.status] || "badge-neutral"}`}>{r.status}</span>
                    </td>
                    <td>{r.amount} {r.currency}</td>
                    <td>{r.charges ?? "—"}</td>
                    <td>{r.settlement_reference || "—"}</td>
                    <td>{r.rejection_reason || "—"}</td>
                    <td>
                      <button className="btn btn-secondary btn-sm" onClick={() => toggleDetails(r.job_id)}>
                        {expandedJobId === r.job_id ? "Hide" : "View"}
                      </button>
                    </td>
                  </tr>
                  {expandedJobId === r.job_id && (
                    <tr>
                      <td colSpan={10}>
                        {loadingDetail && !jobDetails[r.job_id] ? (
                          <p style={{ color: "var(--color-text-light)" }}>Loading details…</p>
                        ) : (
                          <div style={{ padding: "8px 4px" }}>
                            <h4 style={{ marginBottom: 8 }}>Beneficiaries — Job {r.job_id}</h4>
                            <div style={{ overflowX: "auto" }}>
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

                            <h4 style={{ margin: "16px 0 8px" }}>Supporting documents</h4>
                            {(jobDocuments[r.job_id] || []).length === 0 ? (
                              <p style={{ color: "var(--color-text-light)" }}>No documents attached.</p>
                            ) : (
                              <ul style={{ listStyle: "none", padding: 0, margin: 0 }}>
                                {jobDocuments[r.job_id].map((d) => (
                                  <li key={d.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "6px 0" }}>
                                    <span>
                                      {d.file_name}{" "}
                                      <span style={{ color: "var(--color-text-light)", fontSize: "var(--font-size-xs)" }}>
                                        ({formatBytes(d.file_size)})
                                      </span>
                                    </span>
                                    <a className="btn btn-secondary btn-sm" href={getDocumentDownloadUrl(d.id)} target="_blank" rel="noreferrer">
                                      Download
                                    </a>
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
          <div style={{ overflowX: "auto" }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Username</th>
                  <th>File</th>
                  <th>Size</th>
                  <th>Job Status</th>
                  <th>Uploaded</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {documents.map((d) => (
                  <tr key={d.id}>
                    <td>{d.username}</td>
                    <td>{d.file_name}</td>
                    <td>{formatBytes(d.file_size)}</td>
                    <td>
                      <span className={`badge ${STATUS_BADGE[d.job_status] || "badge-neutral"}`}>{d.job_status}</span>
                    </td>
                    <td>{new Date(d.uploaded_at).toLocaleString()}</td>
                    <td>
                      <a className="btn btn-secondary btn-sm" href={getDocumentDownloadUrl(d.id)} target="_blank" rel="noreferrer">
                        Download
                      </a>
                    </td>
                  </tr>
                ))}
                {documents.length === 0 && (
                  <tr>
                    <td colSpan={6} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                      No documents uploaded yet.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}
