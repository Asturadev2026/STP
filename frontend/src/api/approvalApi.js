import apiClient from "./apiClient";

export const getPendingApprovals = () => apiClient.get("/payment-approvals/pending").then((r) => r.data);

export const getApprovalDetail = (jobId) => apiClient.get(`/payment-approvals/${jobId}/detail`).then((r) => r.data);

// decision = { decision_code, explanation } — required by the server only for flagged payments.
export const approvePayment = (approvalId, decision) =>
  apiClient.post(`/payment-approvals/${approvalId}/approve`, decision || {}).then((r) => r.data);

export const rejectPayment = (approvalId, reason, decisionCode) =>
  apiClient.post(`/payment-approvals/${approvalId}/reject`, { reason, decision_code: decisionCode }).then((r) => r.data);

export const escalatePayment = (approvalId, note) =>
  apiClient.post(`/payment-approvals/${approvalId}/escalate`, { note }).then((r) => r.data);
