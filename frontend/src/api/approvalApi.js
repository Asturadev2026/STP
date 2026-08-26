import apiClient from "./apiClient";

export const getPendingApprovals = () => apiClient.get("/payment-approvals/pending").then((r) => r.data);

export const getApprovalDetail = (jobId) => apiClient.get(`/payment-approvals/${jobId}/detail`).then((r) => r.data);

export const approvePayment = (approvalId) =>
  apiClient.post(`/payment-approvals/${approvalId}/approve`).then((r) => r.data);

export const rejectPayment = (approvalId, reason) =>
  apiClient.post(`/payment-approvals/${approvalId}/reject`, { reason }).then((r) => r.data);
