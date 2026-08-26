import apiClient from "./apiClient";

export const getAccounts = () => apiClient.get("/bulk-payment/accounts").then((r) => r.data);

export const getFxRates = () => apiClient.get("/bulk-payment/fx-rates").then((r) => r.data);

export const getDropdowns = () => apiClient.get("/bulk-payment/dropdowns").then((r) => r.data);

export const submitBulkPayment = (payload) => apiClient.post("/bulk-payment/submit", payload).then((r) => r.data);

export const getJobStatus = (jobId) => apiClient.get(`/bulk-payment/status/${jobId}`).then((r) => r.data);

export const getMyPayments = () => apiClient.get("/bulk-payment/my-payments").then((r) => r.data);

export const getDraft = () => apiClient.get("/bulk-payment/draft").then((r) => r.data);

export const saveDraft = (payload) => apiClient.put("/bulk-payment/draft", { payload }).then((r) => r.data);

export const deleteDraft = () => apiClient.delete("/bulk-payment/draft").then((r) => r.data);
