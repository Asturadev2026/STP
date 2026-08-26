import apiClient from "./apiClient";

export const uploadDocuments = (jobId, files) => {
  const formData = new FormData();
  Array.from(files).forEach((file) => formData.append("files", file));
  // Override apiClient's default JSON content-type so axios/the browser sets the correct
  // multipart boundary itself instead of sending an unparseable fixed header.
  return apiClient
    .post(`/documents/jobs/${jobId}`, formData, { headers: { "Content-Type": undefined } })
    .then((r) => r.data);
};

export const getJobDocuments = (jobId) => apiClient.get(`/documents/jobs/${jobId}`).then((r) => r.data);

export const getAllDocuments = () => apiClient.get("/documents").then((r) => r.data);

export const getDocumentDownloadUrl = (documentId) => `${apiClient.defaults.baseURL}/documents/${documentId}/download`;
