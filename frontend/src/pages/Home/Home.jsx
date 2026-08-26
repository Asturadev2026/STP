import { Link, Navigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import { APP_NAME } from "../../config/brand";

const LINKS_BY_ROLE = {
  RM: [
    { to: "/approvals", label: "Pending approvals", desc: "Review and action payments awaiting your sign-off", icon: "✅" },
    { to: "/customers", label: "Customer management", desc: "Search and manage your customer portfolio", icon: "👥" },
    { to: "/admin/remittances", label: "Remittance ledger", desc: "View completed and failed remittances", icon: "📒" },
    { to: "/register-customer", label: "Register a customer", desc: "Onboard a new customer account", icon: "➕" },
  ],
  PAYMENT_TEAM: [
    { to: "/admin/remittances", label: "Remittance ledger", desc: "View completed and failed remittances", icon: "📒" },
    { to: "/admin/security-logs", label: "Security logs", desc: "Audit trail of account and login activity", icon: "🛡️" },
  ],
  ADMIN: [
    { to: "/admin/dashboard", label: "Dashboard", desc: "Staff overview and account management", icon: "📊" },
    { to: "/admin/charges", label: "Charge rules", desc: "Configure commission and fee schedules", icon: "⚙️" },
    { to: "/admin/remittances", label: "Remittance ledger", desc: "View completed and failed remittances", icon: "📒" },
    { to: "/admin/security-logs", label: "Security logs", desc: "Audit trail of account and login activity", icon: "🛡️" },
    { to: "/register-staff", label: "Register staff", desc: "Add a new RM or transaction viewer", icon: "➕" },
  ],
  SUPER_ADMIN: [
    { to: "/super-admin/dashboard", label: "System dashboard", desc: "Platform-wide health and activity overview", icon: "📊" },
    { to: "/super-admin/config", label: "System configuration", desc: "Security policy and maintenance mode", icon: "⚙️" },
    { to: "/super-admin/admins", label: "Manage staff", desc: "Manage admin accounts", icon: "👥" },
    { to: "/super-admin/transaction-security-log", label: "Security transactions", desc: "Per-login security scorecards", icon: "🔐" },
    { to: "/admin/charges", label: "Charge rules", desc: "Configure commission and fee schedules", icon: "💳" },
    { to: "/admin/security-logs", label: "Security logs", desc: "Audit trail of account and login activity", icon: "🛡️" },
    { to: "/register-staff", label: "Register an admin", desc: "Add a new admin account", icon: "➕" },
  ],
};

export default function Home() {
  const { user } = useAuth();

  // Customers have exactly one thing to do here, so skip the dashboard entirely and land
  // straight on the bulk payment form instead of a page of nav cards.
  if (user?.role === "CUSTOMER") {
    return <Navigate to="/bulk-payment" replace />;
  }

  const links = LINKS_BY_ROLE[user?.role] || [];

  return (
    <div className="page">
      <span className="eyebrow">{APP_NAME}</span>
      <h1>Welcome back, {user?.full_name || user?.username}</h1>
      <p style={{ color: "var(--color-text-light)", marginBottom: 28 }}>
        Here's what you can do from your {user?.role?.replace(/_/g, " ").toLowerCase()} workspace.
      </p>
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(260px, 1fr))", gap: 16 }}>
        {links.map((link) => (
          <Link key={link.to} to={link.to} className="nav-card">
            <span className="nav-card-icon" aria-hidden="true">{link.icon}</span>
            <div>
              <div className="nav-card-title">{link.label}</div>
              <div className="nav-card-desc">{link.desc}</div>
            </div>
          </Link>
        ))}
      </div>
    </div>
  );
}
