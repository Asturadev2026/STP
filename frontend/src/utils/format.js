// Turns an enum-style status from the API (AWAITING_APPROVAL, PAYMENT_TEAM, …) into readable
// text. Badges are upper-cased by CSS, so this only needs to split the words.
export function statusLabel(value) {
  if (!value) return "—";
  const text = String(value).replace(/_/g, " ").toLowerCase();
  return text.charAt(0).toUpperCase() + text.slice(1);
}
