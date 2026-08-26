import { Link, NavLink, useNavigate } from "react-router-dom";
import { APP_NAME } from "../../config/brand";
import { useAuth } from "../../context/AuthContext";

const NAV_LINKS_BY_ROLE = {
  CUSTOMER: [
    { to: "/bulk-payment", label: "Bulk Payment" },
    { to: "/payment-history", label: "Payment History" },
  ],
  RM: [
    { to: "/customers", label: "Customers" },
    { to: "/admin/remittances", label: "Remittances" },
    { to: "/approvals", label: "Pending Approvals" },
    { to: "/register-customer", label: "Register Customer" },
  ],
  PAYMENT_TEAM: [
    { to: "/admin/remittances", label: "Remittances" },
    { to: "/admin/security-logs", label: "Security Logs" },
  ],
  ADMIN: [
    { to: "/admin/dashboard", label: "Dashboard" },
    { to: "/admin/charges", label: "Charge Rules" },
    { to: "/register-staff", label: "Register Staff" },
    { to: "/admin/security-logs", label: "Security Logs" },
  ],
  SUPER_ADMIN: [
    { to: "/super-admin/admins", label: "Manage Staff" },
    { to: "/super-admin/config", label: "System Config" },
    { to: "/super-admin/dashboard", label: "System Dashboard" },
    { to: "/super-admin/transaction-security-log", label: "Security Transactions" },
  ],
};

const ROLE_LABELS = {
  CUSTOMER: "Customer",
  RM: "Relationship Manager",
  PAYMENT_TEAM: "Transaction Viewer",
  ADMIN: "Admin",
  SUPER_ADMIN: "Super Admin",
};

export default function Header() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const handleLogout = async () => {
    await logout();
    navigate("/login");
  };

  const navLinks = (user && !user.first_login && NAV_LINKS_BY_ROLE[user.role]) || [];

  return (
    <header className="app-header">
      <div className="app-header-top">
        <Link to="/" className="app-header-brand">
          <span className="mark-badge">Z</span>
          {APP_NAME}
        </Link>
        {user && (
          <div className="app-header-user">
            <div className="app-header-user-meta">
              <strong>{user.full_name || user.username}</strong>
              <div>
                <span className="role-pill">{ROLE_LABELS[user.role] || user.role}</span>
              </div>
            </div>
            <button className="btn btn-secondary btn-sm" onClick={handleLogout}>
              Log out
            </button>
          </div>
        )}
      </div>
      {navLinks.length > 0 && (
        <nav className="app-header-nav">
          {navLinks.map((link) => (
            <NavLink key={link.to} to={link.to} className={({ isActive }) => `app-nav-link${isActive ? " active" : ""}`}>
              {link.label}
            </NavLink>
          ))}
        </nav>
      )}
    </header>
  );
}
