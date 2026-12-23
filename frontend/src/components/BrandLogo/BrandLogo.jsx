import { useState } from "react";
import { APP_NAME } from "../../config/brand";

// Logo files live in frontend/public. "mark" is the wordmark only (header bar);
// "full" includes the tagline (login screen). Falls back to a letter badge if a file is missing.
const FILES = { mark: "/bankone-wordmark.png", full: "/bankone-logo.png" };

export default function BrandLogo({ variant = "mark", height = 22 }) {
  const [failed, setFailed] = useState(false);
  if (failed)
    return (
      <>
        <span className="mark-badge">{APP_NAME.charAt(0)}</span>
        {APP_NAME}
      </>
    );
  return (
    <span className="brand-logo-chip">
      <img src={FILES[variant]} alt={APP_NAME} style={{ height }} onError={() => setFailed(true)} />
    </span>
  );
}
