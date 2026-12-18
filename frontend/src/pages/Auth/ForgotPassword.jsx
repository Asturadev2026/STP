import { useState } from "react";
import { Link } from "react-router-dom";
import { forgotPassword } from "../../api/authApi";
import AuthLayout from "../../layout/AuthLayout";
import { getErrorMessage } from "../../utils/apiError";

export default function ForgotPassword() {
  const [email, setEmail] = useState("");
  const [submitted, setSubmitted] = useState(false);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const result = await forgotPassword(email);
      setMessage(result.message);
      setSubmitted(true);
    } catch (err) {
      setError(getErrorMessage(err, "Something went wrong. Please try again."));
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout>
      <div className="auth-form-card">
        <h1>Forgot password</h1>
        <p className="auth-form-subtitle">
          Enter your account's registered email — if it's registered, we'll email you a
          temporary password and your username.
        </p>
        {error && <div className="alert alert-error">{error}</div>}
        {message && <div className="alert alert-success">{message}</div>}

        {!submitted && (
          <form onSubmit={handleSubmit}>
            <div className="field">
              <label htmlFor="email">Email address</label>
              <input
                id="email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
                autoFocus
              />
            </div>
            <button className="btn btn-primary" type="submit" disabled={loading} style={{ width: "100%" }}>
              {loading ? "Sending…" : "Send temporary password"}
            </button>
          </form>
        )}

        <p style={{ marginTop: 18, textAlign: "center" }}>
          <Link to="/login" style={{ color: "var(--color-primary)", fontSize: "var(--font-size-sm)", fontWeight: 600 }}>
            Back to sign in
          </Link>
        </p>
      </div>
    </AuthLayout>
  );
}
