import { useEffect, useState } from "react";
import { getSystemDashboard } from "../../api/superAdminApi";
import { statusLabel } from "../../utils/format";

export default function SystemDashboard() {
  const [summary, setSummary] = useState(null);

  useEffect(() => {
    getSystemDashboard().then(setSummary).catch(() => setSummary(null));
  }, []);

  if (!summary) return <div className="page">Loading…</div>;

  return (
    <div className="page">
      <h1>System dashboard</h1>

      <div className="card-grid">
        <div className="card">
          <h3>Users by role</h3>
          {summary.users_by_role.map((u) => (
            <div key={u.role} className="flex-between">
              <span>{u.role}</span>
              <strong>{u.count}</strong>
            </div>
          ))}
        </div>

        <div className="card">
          <h3>Jobs by status</h3>
          {summary.jobs_by_status.map((j) => (
            <div key={j.status} className="flex-between">
              <span>{statusLabel(j.status)}</span>
              <strong>{j.count}</strong>
            </div>
          ))}
        </div>

        <div className="card">
          <h3>Pending approvals</h3>
          <div className="stat-value">{summary.pending_approvals}</div>
        </div>

        <div className="card">
          <h3>System health</h3>
          {summary.latest_health.map((h) => (
            <div key={h.component} className="flex-between">
              <span>{h.component}</span>
              <span className={`badge ${h.status === "UP" ? "badge-success" : "badge-error"}`}>
                {h.status} ({h.latency_ms}ms)
              </span>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
