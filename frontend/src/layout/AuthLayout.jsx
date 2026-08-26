import { APP_NAME } from "../config/brand";

const FEATURES = [
  { icon: "🔒", label: "Bank-grade encryption on every session" },
  { icon: "🛡️", label: "OTP + captcha verification on every login" },
  { icon: "📊", label: "Full audit trail for every transaction" },
];

export default function AuthLayout({ children }) {
  return (
    <div className="auth-shell">
      <div className="auth-hero">
        <div className="auth-hero-mark">
          <span className="mark-badge">Z</span>
          {APP_NAME}
        </div>
        <div className="auth-hero-content">
          <h2>Bulk payments, handled with institutional-grade control.</h2>
          <p>
            Submit, approve, and track cross-border bulk payments with role-based approvals,
            live compliance checks, and a complete security audit trail.
          </p>
        </div>
        <div className="auth-hero-features">
          {FEATURES.map((f) => (
            <div className="feature" key={f.label}>
              <span className="feature-icon" aria-hidden="true">{f.icon}</span>
              {f.label}
            </div>
          ))}
        </div>
      </div>
      <div className="auth-form-panel">{children}</div>
    </div>
  );
}
