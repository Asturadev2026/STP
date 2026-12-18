import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { getCaptcha, loginUser } from "../../api/authApi";
import AuthLayout from "../../layout/AuthLayout";
import { getErrorMessage } from "../../utils/apiError";

export default function Login() {
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [captcha, setCaptcha] = useState(null);
  const [captchaAnswer, setCaptchaAnswer] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const navigate = useNavigate();

  const refreshCaptcha = () => {
    setCaptchaAnswer("");
    getCaptcha().then(setCaptcha).catch(() => setCaptcha(null));
  };

  useEffect(() => {
    refreshCaptcha();
  }, []);

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const result = await loginUser(username, password, captcha?.captcha_id, captchaAnswer);
      if (result.success) {
        navigate("/otp", { state: { userId: result.pending_user_id } });
      } else {
        setError(result.message);
        refreshCaptcha();
      }
    } catch (err) {
      setError(getErrorMessage(err, "Login failed. Please try again."));
      refreshCaptcha();
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout>
      <div className="auth-form-card">
        <h1>Welcome back</h1>
        <p className="auth-form-subtitle">Sign in to your account to continue</p>
        {error && <div className="alert alert-error">{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="field">
            <label htmlFor="username">Username</label>
            <input id="username" value={username} onChange={(e) => setUsername(e.target.value)} required autoFocus />
          </div>
          <div className="field">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="captcha">{captcha ? captcha.question : "Loading captcha…"}</label>
            <div className="input-group">
              <input
                id="captcha"
                value={captchaAnswer}
                onChange={(e) => setCaptchaAnswer(e.target.value)}
                required
                autoComplete="off"
              />
              <button
                type="button"
                className="icon-btn"
                onClick={refreshCaptcha}
                disabled={!captcha}
                title="Get a new captcha"
                aria-label="Refresh captcha"
              >
                ⟳
              </button>
            </div>
          </div>
          <button className="btn btn-primary" type="submit" disabled={loading || !captcha} style={{ width: "100%" }}>
            {loading ? "Signing in…" : "Sign in"}
          </button>
        </form>
        <p style={{ marginTop: 18, textAlign: "center" }}>
          <Link to="/forgot-password" style={{ color: "var(--color-primary)", fontSize: "var(--font-size-sm)", fontWeight: 600 }}>
            Forgot password?
          </Link>
        </p>
      </div>
    </AuthLayout>
  );
}
