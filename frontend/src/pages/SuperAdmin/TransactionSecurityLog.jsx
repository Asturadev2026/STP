import { useEffect, useState } from "react";
import { getTransactionSecurityLogExportUrl, getTransactionSecurityLogs } from "../../api/superAdminApi";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";

const emptyFilters = { username: "", status: "", dateFrom: "", dateTo: "" };

const scorecardBadge = (value) => {
  if (!value || value === "N/A") return <span className="badge badge-neutral">N/A</span>;
  return <span className={`badge ${value === "VALIDATED" ? "badge-success" : "badge-error"}`}>{value}</span>;
};

export default function TransactionSecurityLog() {
  const [logs, setLogs] = useState([]);
  const [filters, setFilters] = useState(emptyFilters);
  const { pageItems: pagedLogs, pagination } = usePagination(logs);

  useEffect(() => {
    getTransactionSecurityLogs(emptyFilters).then(setLogs).catch(() => setLogs([]));
  }, []);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));

  const handleSearch = (e) => {
    e.preventDefault();
    getTransactionSecurityLogs(filters).then(setLogs).catch(() => setLogs([]));
  };

  const handleReset = () => {
    setFilters(emptyFilters);
    getTransactionSecurityLogs(emptyFilters).then(setLogs).catch(() => setLogs([]));
  };

  return (
    <div className="page">
      <h1>Transaction Security Log</h1>

      <form className="card" onSubmit={handleSearch}>
        <h3>Search &amp; Filter</h3>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
          <Field label="Username">
            <input value={filters.username} onChange={updateFilter("username")} placeholder="Search username..." />
          </Field>
          <Field label="Status">
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All Statuses</option>
              <option value="SUCCESS">Success</option>
              <option value="FAILED">Failed</option>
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
          <a className="btn btn-secondary" href={getTransactionSecurityLogExportUrl(filters)} target="_blank" rel="noreferrer">
            Export CSV
          </a>
        </div>
      </form>

      <div className="card">
        <h3>Transaction Security Logs ({logs.length} total)</h3>
        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Username</th>
                <th>Status</th>
                <th>Password</th>
                <th>Captcha</th>
                <th>OTP</th>
                <th>Security Q</th>
                <th>Device</th>
                <th>Geo</th>
                <th>Date</th>
              </tr>
            </thead>
            <tbody>
              {pagedLogs.map((log) => (
                <tr key={log.id}>
                  <td>{log.username || "—"}</td>
                  <td>
                    <span className={`badge ${log.status === "SUCCESS" ? "badge-success" : "badge-error"}`}>{log.status}</span>
                  </td>
                  <td>{scorecardBadge(log.password)}</td>
                  <td>{scorecardBadge(log.captcha)}</td>
                  <td>{scorecardBadge(log.otp)}</td>
                  <td>{scorecardBadge(log.security_question)}</td>
                  <td>{scorecardBadge(log.device)}</td>
                  <td>{log.geo && log.geo !== "N/A" ? log.geo : "—"}</td>
                  <td className="nowrap">{new Date(log.created_at).toLocaleString()}</td>
                </tr>
              ))}
              {logs.length === 0 && (
                <tr>
                  <td colSpan={9} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No records found.</td>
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
