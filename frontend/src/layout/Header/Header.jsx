import { Link, NavLink, useNavigate } from "react-router-dom";
import { APP_NAME } from "../../config/brand";
import { NAV_BY_ROLE, ROLE_LABELS } from "../../config/navigation";
import { useAuth } from "../../context/AuthContext";


export default function Header() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const handleLogout = async () => {
    await logout();
    navigate("/login");
  };

  const navLinks = (user && !user.first_login && NAV_BY_ROLE[user.role]) || [];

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
