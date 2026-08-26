import { APP_NAME } from "../../config/brand";

export default function Footer() {
  return (
    <footer
      style={{
        textAlign: "center",
        padding: "24px",
        color: "var(--color-text-muted)",
        fontSize: "var(--font-size-xs)",
      }}
    >
      © {new Date().getFullYear()} {APP_NAME}. All rights reserved.
    </footer>
  );
}
