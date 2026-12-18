import { useEffect, useState } from "react";
import { getDashboard, getUsers, lockUser, resetUserPassword, unlockUser } from "../../api/adminApi";
import { useToast } from "../../context/ToastContext";
import { ROLE_LABELS } from "../../config/navigation";
import Field from "../../components/Field/Field";

const ROLE_OPTIONS = [
  { value: "", label: "All" },
  { value: "RM", label: "Relationship Manager" },
  { value: "PAYMENT_TEAM", label: "Transaction Viewer" },
];

export default function Dashboard() {
  const [stats, setStats] = useState(null);
  const [users, setUsers] = useState([]);
  const [filters, setFilters] = useState({ role: "", search: "", status: "", createdFrom: "", createdTo: "" });
  const { showToast } = useToast();

  const load = (activeFilters = filters) => {
    getUsers(activeFilters).then(setUsers).catch(() => setUsers([]));
  };

  useEffect(() => {
    getDashboard().then(setStats).catch(() => setStats(null));
    load(filters);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));

  const handleSearch = (e) => {
    e.preventDefault();
    load(filters);
  };

  const handleReset = () => {
    const cleared = { role: "", search: "", status: "", createdFrom: "", createdTo: "" };
    setFilters(cleared);
    load(cleared);
  };

  const handleLockToggle = async (u) => {
    const action = u.is_locked ? unlockUser : lockUser;
    const result = await action(u.id);
    showToast(result.message, result.success ? "success" : "error");
    load();
  };

  const handleReset2 = async (u) => {
    const result = await resetUserPassword(u.id);
    showToast(result.success ? `A new temporary password has been emailed to ${u.email}.` : result.message, result.success ? "success" : "error");
  };

  return (
    <div className="page">
      <h1>Admin Dashboard</h1>

      {stats && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16, marginBottom: 16 }}>
          <div className="stat-card">
            <div className="stat-label">Total Staff</div>
            <div className="stat-value">{stats.total}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Active</div>
            <div className="stat-value" style={{ color: "var(--color-success)" }}>{stats.active}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Locked</div>
            <div className="stat-value" style={{ color: "var(--color-error)" }}>{stats.locked}</div>
          </div>
        </div>
      )}

      <form className="card" onSubmit={handleSearch}>
        <h3>Search &amp; Filter</h3>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
          <Field label="Username / Employee ID">
            <input value={filters.search} onChange={updateFilter("search")} placeholder="Search..." />
          </Field>
          <Field label="Role">
            <select value={filters.role} onChange={updateFilter("role")}>
              {ROLE_OPTIONS.map((r) => (
                <option key={r.value} value={r.value}>
                  {r.label}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Status">
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All</option>
              <option value="Active">Active</option>
              <option value="Locked">Locked</option>
            </select>
          </Field>
          <Field label="Created From">
            <input type="date" value={filters.createdFrom} onChange={updateFilter("createdFrom")} />
          </Field>
          <Field label="Created To">
            <input type="date" value={filters.createdTo} onChange={updateFilter("createdTo")} />
          </Field>
        </div>
        <div className="row-actions">
          <button className="btn btn-primary" type="submit">Search</button>
          <button className="btn btn-secondary" type="button" onClick={handleReset}>Reset</button>
        </div>
      </form>

      <div className="card">
        <h3>Staff Members ({users.length} total)</h3>
        <div className="table-wrap"><table className="data-table">
          <thead>
            <tr>
              <th>Employee ID</th>
              <th>Name</th>
              <th>Email</th>
              <th>Role</th>
              <th>Status</th>
              <th>Failed Attempts</th>
              <th>Last Login</th>
              <th>Created At</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            {users.map((u) => (
              <tr key={u.id}>
                <td>{u.username}</td>
                <td>{u.full_name || "—"}</td>
                <td className="wrap-anywhere">{u.email}</td>
                <td>{ROLE_LABELS[u.role] || u.role}</td>
                <td>
                  <span className={`badge ${u.is_locked ? "badge-error" : "badge-success"}`}>{u.is_locked ? "Locked" : "Active"}</span>
                </td>
                <td>{u.failed_attempts}</td>
                <td>{u.last_login_at ? new Date(u.last_login_at).toLocaleString() : "—"}</td>
                <td>{new Date(u.created_at).toLocaleString()}</td>
                <td className="actions-cell"><div className="row-actions">
                  <button className="btn btn-secondary btn-sm" onClick={() => handleLockToggle(u)}>
                    {u.is_locked ? "Unlock" : "Lock"}
                  </button>
                  <button className="btn btn-secondary btn-sm" onClick={() => handleReset2(u)}>
                    Reset Password
                  </button>
                </div></td>
              </tr>
            ))}
            {users.length === 0 && (
              <tr>
                <td colSpan={9} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No staff found.</td>
              </tr>
            )}
          </tbody>
        </table></div>
      </div>
    </div>
  );
}
