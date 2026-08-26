import axios from "axios";

const apiClient = axios.create({
  baseURL: `${import.meta.env.VITE_API_URL || "http://localhost:5080"}/api`,
  withCredentials: true,
  headers: { "Content-Type": "application/json" },
});

apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    // /auth/me is a "am I logged in?" probe that AuthContext calls on every app load — a 401
    // from it just means "not logged in yet," which is completely expected on any public page
    // (forgot-password, a fresh tab, etc.), not "your session just expired." Redirecting on it
    // caused a bounce-back-to-login loop on any page reached via a full page load rather than
    // client-side routing. Only a 401 from an actual authenticated request means the session
    // is gone and the user should be sent to /login.
    const isAuthProbe = error.config?.url?.includes("/auth/me");
    if (error.response?.status === 401 && !isAuthProbe && window.location.pathname !== "/login") {
      window.location.href = "/login";
    }
    return Promise.reject(error);
  }
);

export default apiClient;
