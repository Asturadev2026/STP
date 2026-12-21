import apiClient from "./apiClient";

export const getInwardCustomers = () => apiClient.get("/inward/customers").then((r) => r.data);
export const submitInwardPayment = (body) => apiClient.post("/inward/payments", body).then((r) => r.data);
export const getInwardPayments = (status) =>
  apiClient.get("/inward/payments", { params: status ? { status } : {} }).then((r) => r.data);
export const getInwardPayment = (id) => apiClient.get(`/inward/payments/${id}`).then((r) => r.data);
export const getAwaitingCover = () => apiClient.get("/inward/awaiting-cover").then((r) => r.data);
export const buildCoverMessage = (messageType, paymentIds) =>
  apiClient.post("/inward/simulator/build", { message_type: messageType, payment_ids: paymentIds }).then((r) => r.data);
export const sendCoverMessage = (messageType, messageText) =>
  apiClient.post("/inward/simulator/send", { message_type: messageType, message_text: messageText }).then((r) => r.data);
export const approveInward = (id) => apiClient.post(`/inward/payments/${id}/approve`).then((r) => r.data);
export const rejectInward = (id, reason) => apiClient.post(`/inward/payments/${id}/reject`, { reason }).then((r) => r.data);
