import apiClient from "./apiClient";

export const getComplianceStats = () => apiClient.get("/compliance/stats").then((r) => r.data);
export const getComplianceCases = (status) =>
  apiClient.get("/compliance/cases", { params: status ? { status } : {} }).then((r) => r.data);
export const getComplianceDetail = (jobId) => apiClient.get(`/compliance/cases/${jobId}`).then((r) => r.data);
export const getDecisionCodes = () => apiClient.get("/compliance/decision-codes").then((r) => r.data);
