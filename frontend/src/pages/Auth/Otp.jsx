import { useState } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import { resendOtp, verifyOtp } from "../../api/authApi";
import { useAuth } from "../../context/AuthContext";
import { APP_NAME } from "../../config/brand";
import AuthLayout from "../../layout/AuthLayout";
import { getErrorMessage } from "../../utils/apiError";

export default function Otp() {
  const { state } = useLocation();
  const navigate = useNavigate();
  const { refresh } = useAuth();
  const [code, setCode] = useState("");
  const [error, setError] = useState("");
  const [info, setInfo] = useState("");
  const [loading, setLoading] = useState(false);

  const userId = state?.userId;

  // Opened directly (no login in progress): send them back to sign in. Done with <Navigate>
  // rather than calling navigate() during render, which left a blank page.
  if (!userId) {
    return <Navigate to="/login" replace />;
  }

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const result = await verifyOtp(userId, code);
      if (result.success) {
        await refresh();
        navigate(result.user?.first_login ? "/change-password" : "/");
      } else {
        setError(result.message);
      }
    } catch (err) {
      setError(getErrorMessage(err, "Verification failed."));
    } finally {
      setLoading(false);
    }
  };

  const handleResend = async () => {
    setError("");
    setInfo("");
    const result = await resendOtp(userId);
    setInfo(result.message);
  };

  return (
    <AuthLayout>
      <div className="auth-form-card">
        <h1>Verify it&apos;s you</h1>
        <p className="auth-form-subtitle">
          Enter the verification code sent to your registered email for {APP_NAME}.
        </p>
        {error && <div className="alert alert-error">{error}</div>}
        {info && <div className="alert alert-success">{info}</div>}
        <form onSubmit={handleSubmit}>
          <div className="field">
            <label htmlFor="code">Verification code</label>
            <input
              id="code"
              value={code}
              onChange={(e) => setCode(e.target.value)}
              maxLength={4}
              inputMode="numeric"
              required
              autoFocus
            />
          </div>
          <button className="btn btn-primary" type="submit" disabled={loading} style={{ width: "100%" }}>
            {loading ? "Verifying…" : "Verify"}
          </button>
        </form>
        <button className="btn btn-secondary btn-sm" style={{ marginTop: 12, width: "100%" }} onClick={handleResend}>
          Resend code
        </button>
      </div>
    </AuthLayout>
  );
}
