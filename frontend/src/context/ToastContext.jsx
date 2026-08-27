import { createContext, useCallback, useContext, useState } from "react";

const ToastContext = createContext(null);

let idCounter = 0;

export function ToastProvider({ children }) {
  const [toasts, setToasts] = useState([]);

  const showToast = useCallback((message, type = "info") => {
    const id = ++idCounter;
    setToasts((prev) => [...prev, { id, message, type }]);
    setTimeout(() => setToasts((prev) => prev.filter((t) => t.id !== id)), 4000);
  }, []);

  return (
    <ToastContext.Provider value={{ showToast }}>
      {children}
      <div
        style={{
          position: "fixed",
          bottom: 20,
          right: 20,
          zIndex: 2000,
          display: "flex",
          flexDirection: "column-reverse",
          gap: 10,
          maxWidth: "min(360px, calc(100vw - 40px))",
        }}
      >
        {toasts.map((t) => (
          <div
            key={t.id}
            className={`alert ${t.type === "error" ? "alert-error" : "alert-success"}`}
            style={{ boxShadow: "var(--shadow-lg, 0 8px 24px rgba(0,0,0,0.18))", margin: 0 }}
          >
            {t.message}
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error("useToast must be used within ToastProvider");
  return ctx;
}
