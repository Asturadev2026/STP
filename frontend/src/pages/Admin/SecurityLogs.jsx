import { useEffect, useState } from "react";
import { getSecurityLogActions, getSecurityLogSummary, getSecurityLogs, getSecurityLogsExportUrl } from "../../api/adminApi";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";

const emptyFilters = { username: "", action: "", status: "", dateFrom: "", dateTo: "" };

function formatDetails(raw) {
  if (!raw) return "—";
  try {
    const parsed = JSON.parse(raw);
    return typeof parsed === "string" ? parsed : JSON.stringify(parsed);
  } catch {
    return raw;
  }
}

// Lets a long identifier like SUPER_ADMIN_DELETE_ADMIN wrap after an underscore instead of mid-word.
const breakable = (text) => String(text).replace(/_/g, "_\u200B");

export default function SecurityLogs() {
  const [tab, setTab] = useState("logs");
  const [logs, setLogs] = useState([]);
  const [summary, setSummary] = useState(null);
  const [actions, setActions] = useState([]);
  const [filters, setFilters] = useState(emptyFilters);
  const { pageItems: pagedLogs, pagination: logsPagination } = usePagination(logs);

  useEffect(() => {
    getSecurityLogActions().then(setActions).catch(() => setActions([]));
    getSecurityLogs(emptyFilters).then(setLogs).catch(() => setLogs([]));
  }, []);

  useEffect(() => {
    if (tab === "summary" && !summary) {
      getSecurityLogSummary().then(setSummary).catch(() => setSummary(null));
    }
  }, [tab, summary]);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));

  const handleSearch = (e) => {
    e.preventDefault();
    getSecurityLogs(filters).then(setLogs).catch(() => setLogs([]));
  };

  const handleReset = () => {
    setFilters(emptyFilters);
    getSecurityLogs(emptyFilters).then(setLogs).catch(() => setLogs([]));
  };

  return (
    <div className="page">
      <h1>Security Audit Logs</h1>

      <div className="row-actions" style={{ marginBottom: 16 }}>
        <button className={`btn ${tab === "logs" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("logs")}>
          Event Logs
        </button>
        <button className={`btn ${tab === "summary" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("summary")}>
          Today Summary
        </button>
      </div>

      {tab === "logs" && (
        <>
          <form className="card" onSubmit={handleSearch}>
            <h3>Search &amp; Filter</h3>
            <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
              <Field label="Username">
                <input value={filters.username} onChange={updateFilter("username")} placeholder="Search username..." />
              </Field>
              <Field label="Action">
                <select value={filters.action} onChange={updateFilter("action")}>
                  <option value="">All Actions</option>
                  {actions.map((a) => (
                    <option key={a} value={a}>
                      {a}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Status">
                <select value={filters.status} onChange={updateFilter("status")}>
                  <option value="">All Statuses</option>
                  <option value="SUCCESS">Success</option>
                  <option value="FAILED">Failed</option>
                  <option value="PENDING">Pending</option>
                </select>
              </Field>
              <Field label="Date From">
                <input type="date" value={filters.dateFrom} onChange={updateFilter("dateFrom")} />
              </Field>
              <Field label="Date To">
                <input type="date" value={filters.dateTo} onChange={updateFilter("dateTo")} />
              </Field>
            </div>
            <div className="row-actions">
              <button className="btn btn-primary" type="submit">Search</button>
              <button className="btn btn-secondary" type="button" onClick={handleReset}>Reset</button>
              <a className="btn btn-secondary" href={getSecurityLogsExportUrl(filters)} target="_blank" rel="noreferrer">
                Export CSV
              </a>
            </div>
          </form>

          <div className="card">
            <h3>Security Events ({logs.length} total)</h3>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Timestamp</th>
                    <th>Username</th>
                    <th>Action</th>
                    <th>Status</th>
                    <th>IP Address</th>
                    <th>Details</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLogs.map((log) => (
                    <tr key={log.id}>
                      <td className="nowrap">{new Date(log.created_at).toLocaleString()}</td>
                      <td>{log.username || "—"}</td>
                      <td className="nowrap">{log.action}</td>
                      <td>
                        <span className={`badge ${log.action_status === "SUCCESS" ? "badge-success" : log.action_status === "FAILED" ? "badge-error" : "badge-warning"}`}>
                          {log.action_status}
                        </span>
                      </td>
                      <td className="nowrap">{log.ip_address || "—"}</td>
                      <td className="wrap-anywhere">{formatDetails(log.details)}</td>
                    </tr>
                  ))}
                  {logs.length === 0 && (
                    <tr>
                      <td colSpan={6} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No events found.</td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
            {logsPagination}
          </div>
        </>
      )}

      {tab === "summary" && summary && (
        <div className="card-grid">
          <div className="card">
            <h3>Total Events Today</h3>
            <div className="stat-value">{summary.total}</div>
          </div>
          <div className="card">
            <h3>By Status</h3>
            {summary.by_status.map((s) => (
              <div key={s.status} className="flex-between">
                <span>{breakable(s.status)}</span>
                <strong>{s.count}</strong>
              </div>
            ))}
          </div>
          <div className="card">
            <h3>By Action</h3>
            {summary.by_action.map((a) => (
              <div key={a.action} className="flex-between">
                <span>{breakable(a.action)}</span>
                <strong>{a.count}</strong>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
