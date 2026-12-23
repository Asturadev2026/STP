// Single source of truth for role-based navigation. The header nav bar and the Home card
// grid both read from here, so every destination is reachable from both places and uses the
// same name — previously they were two hand-maintained lists that had drifted apart (the nav
// bar was missing pages the Home cards offered, and the same page had three different names).

export const ROLE_LABELS = {
  CUSTOMER: "Customer",
  RM: "Relationship Manager",
  PAYMENT_TEAM: "Transaction Viewer",
  ADMIN: "Admin",
  SUPER_ADMIN: "Super Admin",
};

const PAYMENT_HISTORY = { to: "/admin/remittances", label: "Payment History", desc: "View completed, failed and rejected payments", icon: "📒" };
const SECURITY_LOGS = { to: "/admin/security-logs", label: "Security Logs", desc: "Audit trail of account and login activity", icon: "🛡️" };
const INWARD_PAYMENTS = { to: "/inward/payments", label: "Inward Remittances", desc: "Incoming international payments and their review queue", icon: "📥" };
const INWARD_SUBMIT = { to: "/inward/submit", label: "Submit Inward Payment", desc: "Enter an incoming payment (generates a mock MT103)", icon: "✉️" };
const INWARD_SIM = { to: "/inward/simulator", label: "Correspondent Bank Simulator", desc: "Send mock MT910 / MT942 cover messages", icon: "🏦" };
const COMPLIANCE = { to: "/compliance", label: "Compliance", desc: "AML and watchlist flags with the full evidence", icon: "⚖️" };
const RULEBOOK = { to: "/admin/rulebook", label: "Compliance Rulebook", desc: "AML rules, country risk, watchlist and screening limits", icon: "📚" };
const CHARGE_RULES = { to: "/admin/charges", label: "Charge Rules", desc: "Configure commission and fee schedules", icon: "💳" };

export const NAV_BY_ROLE = {
  CUSTOMER: [
    { to: "/bulk-payment", label: "Bulk Payment" },
    { to: "/payment-history", label: "Payment History" },
  ],
  RM: [
    { to: "/approvals", label: "Pending Approvals", desc: "Review and action payments awaiting your sign-off", icon: "✅" },
    COMPLIANCE,
    { to: "/customers", label: "Customers", desc: "Search and manage your customer portfolio", icon: "👥" },
    PAYMENT_HISTORY,
    { to: "/register-customer", label: "Register Customer", desc: "Onboard a new customer account", icon: "➕" },
  ],
  PAYMENT_TEAM: [PAYMENT_HISTORY, INWARD_PAYMENTS, SECURITY_LOGS],
  ADMIN: [
    { to: "/admin/dashboard", label: "Dashboard", desc: "Staff overview and account management", icon: "📊" },
    CHARGE_RULES,
    RULEBOOK,
    PAYMENT_HISTORY,
    INWARD_SUBMIT,
    INWARD_SIM,
    INWARD_PAYMENTS,
    SECURITY_LOGS,
    { to: "/register-staff", label: "Register Staff", desc: "Add a new RM or transaction viewer", icon: "➕" },
  ],
  SUPER_ADMIN: [
    { to: "/super-admin/dashboard", label: "System Dashboard", desc: "Platform-wide health and activity overview", icon: "📊" },
    { to: "/super-admin/config", label: "System Config", desc: "Security policy and maintenance mode", icon: "⚙️" },
    { to: "/super-admin/admins", label: "Manage Staff", desc: "Manage admin accounts", icon: "👥" },
    { to: "/super-admin/transaction-security-log", label: "Security Transactions", desc: "Per-login security scorecards", icon: "🔐" },
    CHARGE_RULES,
    PAYMENT_HISTORY,
    INWARD_SUBMIT,
    INWARD_SIM,
    INWARD_PAYMENTS,
    SECURITY_LOGS,
    { to: "/register-staff", label: "Register Admin", desc: "Add a new admin account", icon: "➕" },
  ],
};
