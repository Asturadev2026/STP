import apiClient from "./apiClient";

const toParams = (filters) => {
  const params = {};
  Object.entries(filters || {}).forEach(([key, value]) => {
    if (value !== "" && value !== null && value !== undefined) params[key] = value;
  });
  return params;
};

export const getConfig = () => apiClient.get("/super-admin/config").then((r) => r.data);
export const updateConfig = (key, value) => apiClient.put("/super-admin/config", { key, value }).then((r) => r.data);
export const setMaintenance = (enabled, message) =>
  apiClient.post("/super-admin/maintenance", { enabled, message }).then((r) => r.data);

export const getAdmins = (filters) => apiClient.get("/super-admin/admins", { params: toParams(filters) }).then((r) => r.data);
export const lockAdmin = (userId) => apiClient.post(`/super-admin/admins/${userId}/lock`).then((r) => r.data);
export const unlockAdmin = (userId) => apiClient.post(`/super-admin/admins/${userId}/unlock`).then((r) => r.data);
export const resetAdminPassword = (userId) =>
  apiClient.post(`/super-admin/admins/${userId}/reset-password`).then((r) => r.data);
export const deleteAdmin = (userId) => apiClient.delete(`/super-admin/admins/${userId}`).then((r) => r.data);

export const getSystemDashboard = () => apiClient.get("/system-dashboard/summary").then((r) => r.data);

export const getTransactionSecurityLogs = (filters) =>
  apiClient.get("/transaction-security-log", { params: toParams(filters) }).then((r) => r.data);
export const getTransactionSecurityLogExportUrl = (filters) => {
  const params = new URLSearchParams(toParams(filters)).toString();
  return `${apiClient.defaults.baseURL}/transaction-security-log/export${params ? `?${params}` : ""}`;
};
