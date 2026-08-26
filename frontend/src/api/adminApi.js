import apiClient from "./apiClient";

const toParams = (filters) => {
  const params = {};
  Object.entries(filters || {}).forEach(([key, value]) => {
    if (value !== "" && value !== null && value !== undefined) params[key] = value;
  });
  return params;
};

export const getUsers = (filters) => apiClient.get("/admin/users", { params: toParams(filters) }).then((r) => r.data);
export const getDashboard = () => apiClient.get("/admin/dashboard").then((r) => r.data);
export const lockUser = (userId) => apiClient.post(`/admin/users/${userId}/lock`).then((r) => r.data);
export const unlockUser = (userId) => apiClient.post(`/admin/users/${userId}/unlock`).then((r) => r.data);
export const resetUserPassword = (userId) =>
  apiClient.post(`/admin/users/${userId}/reset-password`).then((r) => r.data);

export const getRemittances = () => apiClient.get("/admin/remittances").then((r) => r.data);

export const getChargeRules = (filters) => apiClient.get("/admin/charges", { params: toParams(filters) }).then((r) => r.data);
export const getChargeHistory = () => apiClient.get("/admin/charges/history").then((r) => r.data);
export const createChargeRule = (payload) => apiClient.post("/admin/charges", payload).then((r) => r.data);
export const deactivateChargeRule = (id) => apiClient.put(`/admin/charges/${id}/deactivate`).then((r) => r.data);

export const getSecurityLogActions = () => apiClient.get("/security/actions").then((r) => r.data);
export const getSecurityLogs = (filters) => apiClient.get("/security/logs", { params: toParams(filters) }).then((r) => r.data);
export const getSecurityLogSummary = () => apiClient.get("/security/logs/summary").then((r) => r.data);
export const getSecurityLogsExportUrl = (filters) => {
  const params = new URLSearchParams(toParams(filters)).toString();
  return `${apiClient.defaults.baseURL}/security/logs/export${params ? `?${params}` : ""}`;
};
