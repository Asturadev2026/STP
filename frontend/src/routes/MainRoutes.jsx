import { Route, Routes } from "react-router-dom";
import RootLayout from "../layout/RootLayout";
import ProtectedRoute from "./ProtectedRoute";
import PublicRoute from "./PublicRoute";

import Login from "../pages/Auth/Login";
import Otp from "../pages/Auth/Otp";
import ChangePassword from "../pages/Auth/ChangePassword";
import ForgotPassword from "../pages/Auth/ForgotPassword";
import RegisterStaff from "../pages/Auth/RegisterStaff";
import RegisterCustomer from "../pages/Auth/RegisterCustomer";
import Home from "../pages/Home/Home";
import BulkPayment from "../pages/BulkPayment/BulkPayment";
import PaymentHistory from "../pages/Customer/PaymentHistory";
import PendingApprovals from "../pages/Admin/PendingApprovals";
import Compliance from "../pages/Admin/Compliance";
import ComplianceRulebook from "../pages/Admin/ComplianceRulebook";
import Dashboard from "../pages/Admin/Dashboard";
import Users from "../pages/Admin/Users";
import Remittances from "../pages/Admin/Remittances";
import ChargeRules from "../pages/Admin/ChargeRules";
import SecurityLogs from "../pages/Admin/SecurityLogs";
import SystemDashboard from "../pages/SuperAdmin/SystemDashboard";
import SystemConfig from "../pages/SuperAdmin/SystemConfig";
import ManageAdmins from "../pages/SuperAdmin/ManageAdmins";
import TransactionSecurityLog from "../pages/SuperAdmin/TransactionSecurityLog";
import NotFound from "../pages/NotFound";

const STAFF_ROLES = ["ADMIN", "SUPER_ADMIN", "RM", "PAYMENT_TEAM"];

import SubmitInward from "../pages/Inward/SubmitInward";
import CoverSimulator from "../pages/Inward/CoverSimulator";
import InwardPayments from "../pages/Inward/InwardPayments";

export default function MainRoutes() {
  return (
    <Routes>
      <Route element={<RootLayout />}>
        <Route element={<PublicRoute />}>
          <Route path="/login" element={<Login />} />
          <Route path="/otp" element={<Otp />} />
          <Route path="/forgot-password" element={<ForgotPassword />} />
        </Route>

        <Route element={<ProtectedRoute />}>
          <Route path="/" element={<Home />} />
          <Route path="/change-password" element={<ChangePassword />} />
        </Route>

        <Route element={<ProtectedRoute roles={["CUSTOMER"]} />}>
          <Route path="/bulk-payment" element={<BulkPayment />} />
          <Route path="/payment-history" element={<PaymentHistory />} />
        </Route>

        <Route element={<ProtectedRoute roles={["RM"]} />}>
          <Route path="/approvals" element={<PendingApprovals />} />
          <Route path="/compliance" element={<Compliance />} />
          <Route path="/register-customer" element={<RegisterCustomer />} />
          <Route path="/customers" element={<Users />} />
        </Route>

        <Route element={<ProtectedRoute roles={["ADMIN"]} />}>
          <Route path="/admin/rulebook" element={<ComplianceRulebook />} />
        </Route>

        <Route element={<ProtectedRoute roles={["ADMIN", "SUPER_ADMIN"]} />}>
          <Route path="/register-staff" element={<RegisterStaff />} />
          <Route path="/admin/dashboard" element={<Dashboard />} />
          <Route path="/admin/charges" element={<ChargeRules />} />
        </Route>

        <Route element={<ProtectedRoute roles={["ADMIN", "SUPER_ADMIN"]} />}>
          <Route path="/inward/submit" element={<SubmitInward />} />
          <Route path="/inward/simulator" element={<CoverSimulator />} />
        </Route>

        <Route element={<ProtectedRoute roles={["ADMIN", "SUPER_ADMIN", "PAYMENT_TEAM"]} />}>
          <Route path="/inward/payments" element={<InwardPayments />} />
          <Route path="/admin/security-logs" element={<SecurityLogs />} />
        </Route>

        <Route element={<ProtectedRoute roles={STAFF_ROLES} />}>
          <Route path="/admin/remittances" element={<Remittances />} />
        </Route>

        <Route element={<ProtectedRoute roles={["SUPER_ADMIN"]} />}>
          <Route path="/super-admin/dashboard" element={<SystemDashboard />} />
          <Route path="/super-admin/config" element={<SystemConfig />} />
          <Route path="/super-admin/admins" element={<ManageAdmins />} />
          <Route path="/super-admin/transaction-security-log" element={<TransactionSecurityLog />} />
        </Route>

        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  );
}
