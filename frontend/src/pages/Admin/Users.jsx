import { useEffect, useState } from "react";
import { getUsers, lockUser, resetUserPassword, unlockUser } from "../../api/adminApi";
import { useToast } from "../../context/ToastContext";

const emptyFilters = { search: "", status: "", createdFrom: "", createdTo: "" };

export default function Users() {
  const [users, setUsers] = useState([]);
  const [filters, setFilters] = useState(emptyFilters);
  const { showToast } = useToast();

  const load = (activeFilters = filters) => getUsers(activeFilters).then(setUsers).catch(() => setUsers([]));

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

  const handleLockToggle = async (user) => {
    const action = user.is_locked ? unlockUser : lockUser;
    const result = await action(user.id);
    showToast(result.message, result.success ? "success" : "error");
    load();
  };

  const handleReset2 = async (user) => {
    const result = await resetUserPassword(user.id);
    showToast(
      result.success ? `A new temporary password has been emailed to ${user.email}.` : result.message,
      result.success ? "success" : "error"
    );
  };

  return (
    <div className="page">
      <h1>Customer Management</h1>

      <form className="card" onSubmit={handleSearch}>
        <h3>Search &amp; Filter</h3>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
          <div className="field">
            <label>Username</label>
            <input value={filters.search} onChange={updateFilter("search")} placeholder="Search username..." />
          </div>
          <div className="field">
            <label>Status</label>
            <select value={filters.status} onChange={updateFilter("status")}>
              <option value="">All</option>
              <option value="Active">Active</option>
              <option value="Locked">Locked</option>
            </select>
          </div>
          <div className="field">
            <label>Created From</label>
            <input type="date" value={filters.createdFrom} onChange={updateFilter("createdFrom")} />
          </div>
          <div className="field">
            <label>Created To</label>
            <input type="date" value={filters.createdTo} onChange={updateFilter("createdTo")} />
          </div>
        </div>
        <div className="row-actions">
          <button className="btn btn-primary" type="submit">Search</button>
          <button className="btn btn-secondary" type="button" onClick={handleReset}>Reset</button>
        </div>
      </form>

      <div className="card">
        <h3>Customers ({users.length} total)</h3>
        <div className="table-wrap"><table className="data-table">
          <thead>
            <tr>
              <th>Username</th>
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
            {users.map((u) => (
              <tr key={u.id}>
                <td>{u.username}</td>
                <td>{u.full_name || "—"}</td>
                <td className="wrap-anywhere">{u.email}</td>
                <td>
                  <span className={`badge ${u.is_locked ? "badge-error" : "badge-success"}`}>
                    {u.is_locked ? "Locked" : "Active"}
                  </span>
                </td>
                <td>{u.failed_attempts}</td>
                <td>{u.last_login_at ? new Date(u.last_login_at).toLocaleString() : "—"}</td>
                <td>{new Date(u.created_at).toLocaleString()}</td>
                <td><div className="row-actions row-actions-nowrap">
                  <button className="btn btn-secondary btn-sm" onClick={() => handleLockToggle(u)}>
                    {u.is_locked ? "Unlock" : "Lock"}
                  </button>
                  <button className="btn btn-secondary btn-sm" onClick={() => handleReset2(u)}>
                    Send Temp Password
                  </button>
                </div></td>
              </tr>
            ))}
            {users.length === 0 && (
              <tr>
                <td colSpan={8} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                  No customers found.
                </td>
              </tr>
            )}
          </tbody>
        </table></div>
      </div>
    </div>
  );
}
