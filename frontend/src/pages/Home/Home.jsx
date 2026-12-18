import { Link, Navigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import { APP_NAME } from "../../config/brand";
import { NAV_BY_ROLE, ROLE_LABELS } from "../../config/navigation";

export default function Home() {
  const { user } = useAuth();

  // Customers have exactly one thing to do here, so skip the dashboard entirely and land
  // straight on the bulk payment form instead of a page of nav cards.
  if (user?.role === "CUSTOMER") {
    return <Navigate to="/bulk-payment" replace />;
  }

  const links = NAV_BY_ROLE[user?.role] || [];

  return (
    <div className="page">
      <span className="eyebrow">{APP_NAME}</span>
      <h1>Welcome back, {user?.full_name || user?.username}</h1>
      <p style={{ color: "var(--color-text-light)", marginBottom: 28 }}>
        Here's what you can do as {ROLE_LABELS[user?.role] || "a user"}.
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
