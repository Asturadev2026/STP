import { useEffect, useState } from "react";
import { deleteAdmin, getAdmins, lockAdmin, resetAdminPassword, unlockAdmin } from "../../api/superAdminApi";
import { useToast } from "../../context/ToastContext";

const ROLE_OPTIONS = [
  { value: "ADMIN", label: "Admin" },
  { value: "RM", label: "Relationship Manager" },
  { value: "PAYMENT_TEAM", label: "Transaction Viewer" },
  { value: "SUPER_ADMIN", label: "Super Admin" },
];

const emptyFilters = { role: "ADMIN", search: "", status: "" };

export default function ManageAdmins() {
  const [admins, setAdmins] = useState([]);
  const [filters, setFilters] = useState(emptyFilters);
  const { showToast } = useToast();

  const load = (activeFilters = filters) => getAdmins(activeFilters).then(setAdmins).catch(() => setAdmins([]));

  useEffect(() => {
    load(filters);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));

  const handleSearch = (e) => {
    e.preventDefault();
    load(filters);
  };

  const handleReset = () => {
    setFilters(emptyFilters);
    load(emptyFilters);
  };

  const handleLockToggle = async (admin) => {
    const action = admin.is_locked ? unlockAdmin : lockAdmin;
    const result = await action(admin.id);
    showToast(result.message, result.success ? "success" : "error");
    load();
  };

  const handleReset2 = async (admin) => {
    const result = await resetAdminPassword(admin.id);
    showToast(
      result.success ? `A new temporary password has been emailed to ${admin.email}.` : result.message,
      result.success ? "success" : "error"
    );
  };

  const handleDelete = async (admin) => {
    if (!window.confirm(`Delete ${admin.username}? This cannot be undone.`)) return;
    await deleteAdmin(admin.id);
    showToast("User deleted.", "success");
    load();
  };

  return (
    <div className="page">
      <h1>Manage Staff</h1>

      <form className="card" onSubmit={handleSearch}>
        <h3>Search &amp; Filter</h3>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
          <div className="field">
            <label>Role</label>
            <select value={filters.role} onChange={updateFilter("role")}>
              {ROLE_OPTIONS.map((r) => (
                <option key={r.value} value={r.value}>
                  {r.label}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label>Username / Employee ID</label>
            <input value={filters.search} onChange={updateFilter("search")} placeholder="Search..." />
          </div>
          <div className="field">
            <label>Status</label>
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All</option>
              <option value="Active">Active</option>
              <option value="Locked">Locked</option>
            </select>
          </div>
        </div>
        <div className="row-actions">
          <button className="btn btn-primary" type="submit">Search</button>
          <button className="btn btn-secondary" type="button" onClick={handleReset}>Reset</button>
        </div>
      </form>

      <div className="card">
        <h3>{ROLE_OPTIONS.find((r) => r.value === filters.role)?.label || "Staff"}s ({admins.length} total)</h3>
        <div className="table-wrap"><table className="data-table">
          <thead>
            <tr>
              <th>Employee ID</th>
              <th>Name</th>
              <th>Email</th>
              <th>Status</th>
              <th>Failed Attempts</th>
              <th>Last Login</th>
              <th>Created At</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            {admins.map((a) => (
              <tr key={a.id}>
                <td>{a.username}</td>
                <td>{a.full_name || "—"}</td>
                <td className="wrap-anywhere">{a.email}</td>
                <td>
                  <span className={`badge ${a.is_locked ? "badge-error" : "badge-success"}`}>
                    {a.is_locked ? "Locked" : "Active"}
                  </span>
                </td>
                <td>{a.failed_attempts}</td>
                <td>{a.last_login_at ? new Date(a.last_login_at).toLocaleString() : "—"}</td>
                <td>{new Date(a.created_at).toLocaleString()}</td>
                <td><div className="row-actions row-actions-nowrap">
                  <button className="btn btn-secondary btn-sm" onClick={() => handleLockToggle(a)}>
                    {a.is_locked ? "Unlock" : "Lock"}
                  </button>
                  <button className="btn btn-secondary btn-sm" onClick={() => handleReset2(a)}>
                    Reset Password
                  </button>
                  {a.role !== "SUPER_ADMIN" && (
                    <button className="btn btn-danger btn-sm" onClick={() => handleDelete(a)}>
                      Delete
                    </button>
                  )}
                </div></td>
              </tr>
            ))}
            {admins.length === 0 && (
              <tr>
                <td colSpan={8} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No records found.</td>
              </tr>
            )}
          </tbody>
        </table></div>
      </div>
    </div>
  );
}
