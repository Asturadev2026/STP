import apiClient from "./apiClient";

export const getCaptcha = () => apiClient.get("/auth/captcha").then((r) => r.data);

export const loginUser = (username, password, captchaId, captchaAnswer) =>
  apiClient
    .post("/auth/login", { username, password, captcha_id: captchaId, captcha_answer: captchaAnswer })
    .then((r) => r.data);

export const verifyOtp = (userId, code) =>
  apiClient.post("/auth/verify-otp", { user_id: userId, code }).then((r) => r.data);

export const resendOtp = (userId) =>
  apiClient.post("/auth/resend-otp", { user_id: userId }).then((r) => r.data);

export const registerStaff = (payload) => apiClient.post("/auth/register", payload).then((r) => r.data);

export const registerCustomer = (payload) => apiClient.post("/auth/register-customer", payload).then((r) => r.data);

export const changePassword = (currentPassword, newPassword) =>
  apiClient
    .post("/auth/change-password", { current_password: currentPassword, new_password: newPassword })
    .then((r) => r.data);

export const forgotPassword = (email) => apiClient.post("/auth/forgot-password", { email }).then((r) => r.data);

export const logout = () => apiClient.post("/auth/logout").then((r) => r.data);

export const getMe = () => apiClient.get("/auth/me").then((r) => r.data);

export const unlockAccount = (userId) => apiClient.post(`/auth/unlock-account/${userId}`).then((r) => r.data);
