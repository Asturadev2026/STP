import apiClient from "./apiClient";

const get = (p, params) => apiClient.get(`/compliance-admin/${p}`, { params }).then((r) => r.data);
const put = (p, b) => apiClient.put(`/compliance-admin/${p}`, b).then((r) => r.data);
const post = (p, b) => apiClient.post(`/compliance-admin/${p}`, b).then((r) => r.data);
const del = (p) => apiClient.delete(`/compliance-admin/${p}`).then((r) => r.data);

export const getRules = () => get("rules");
export const updateRule = (code, body) => put(`rules/${code}`, body);

export const getCountries = () => get("countries");
export const saveCountry = (code, body) => put(`countries/${code}`, body);
export const deleteCountry = (code) => del(`countries/${code}`);

export const getWatchlist = () => get("watchlist");
export const createWatchlist = (body) => post("watchlist", body);
export const updateWatchlist = (ref, body) => put(`watchlist/${ref}`, body);
export const deleteWatchlist = (ref) => del(`watchlist/${ref}`);

export const getSettings = () => get("settings");
export const saveSettings = (body) => put("settings", body);

export const getCodes = () => get("decision-codes");
export const createCode = (body) => post("decision-codes", body);
export const updateCode = (code, body) => put(`decision-codes/${code}`, body);
export const deleteCode = (code) => del(`decision-codes/${code}`);

export const getAudit = (entity) => get("audit", entity ? { entity } : {});
