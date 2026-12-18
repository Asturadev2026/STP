// One place that turns a failed request into a message a person can act on. The API's own
// message wins; otherwise say something specific for the cases that previously all collapsed
// into a generic "failed" line — being rate limited (HTTP 429) and not reaching the server.
export function getErrorMessage(err, fallback = "Something went wrong. Please try again.") {
  const apiMessage = err?.response?.data?.message;
  if (apiMessage) return apiMessage;
  if (err?.response?.status === 429) return "Too many attempts. Please wait a minute and try again.";
  if (!err?.response) return "Can't reach the server. Check your connection and try again.";
  return fallback;
}
