import { Outlet, useLocation } from "react-router-dom";
import Header from "./Header/Header";
import Footer from "./Footer/Footer";

const CHROME_FREE_ROUTES = ["/login", "/otp", "/forgot-password"];

export default function RootLayout() {
  const location = useLocation();
  const isAuthScreen = CHROME_FREE_ROUTES.includes(location.pathname);

  if (isAuthScreen) {
    return <Outlet />;
  }

  return (
    <div style={{ display: "flex", flexDirection: "column", minHeight: "100vh" }}>
      <Header />
      <main style={{ flex: 1 }}>
        <Outlet />
      </main>
      <Footer />
    </div>
  );
}
