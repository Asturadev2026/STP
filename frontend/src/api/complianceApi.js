import apiClient from "./apiClient";

export const getComplianceStats = () => apiClient.get("/compliance/stats").then((r) => r.data);
export const getComplianceCases = (status) =>
  apiClient.get("/compliance/cases", { params: status ? { status } : {} }).then((r) => r.data);
// Short-lived promise cache so a hover (prefetch) and the click that follows share one request.
const detailCache = new Map();
const DETAIL_TTL_MS = 15000;
export const getComplianceDetail = (jobId) => {
  const hit = detailCache.get(jobId);
  if (hit && Date.now() - hit.at < DETAIL_TTL_MS) return hit.promise;
  const promise = apiClient.get(`/compliance/cases/${jobId}`).then((r) => r.data);
  detailCache.set(jobId, { at: Date.now(), promise });
  promise.catch(() => detailCache.delete(jobId));
  return promise;
};
export const invalidateComplianceDetail = (jobId) => detailCache.delete(jobId);
export const getDecisionCodes = () => apiClient.get("/compliance/decision-codes").then((r) => r.data);
