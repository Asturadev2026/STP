import { BrowserRouter } from "react-router-dom";
import { HelmetProvider, Helmet } from "react-helmet-async";
import { AuthProvider } from "./context/AuthContext";
import { ToastProvider } from "./context/ToastContext";
import MainRoutes from "./routes/MainRoutes";
import { APP_NAME } from "./config/brand";

export default function App() {
  return (
    <HelmetProvider>
      <Helmet>
        <title>{APP_NAME}</title>
      </Helmet>
      <BrowserRouter>
        <AuthProvider>
          <ToastProvider>
            <MainRoutes />
          </ToastProvider>
        </AuthProvider>
      </BrowserRouter>
    </HelmetProvider>
  );
}
