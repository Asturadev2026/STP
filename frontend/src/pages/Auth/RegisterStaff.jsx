import { useState } from "react";
import { registerStaff } from "../../api/authApi";
import { useAuth } from "../../context/AuthContext";

// Mirrors the backend's strict creation hierarchy (UserRoles.CanCreate in Models/Entities/User.cs):
// SUPER_ADMIN creates only ADMIN; ADMIN creates only RM/PAYMENT_TEAM.
const CREATABLE_ROLES_BY_CREATOR = {
  SUPER_ADMIN: [{ value: "ADMIN", label: "Admin" }],
  ADMIN: [
    { value: "RM", label: "Relationship Manager" },
    { value: "PAYMENT_TEAM", label: "Transaction Viewer" },
  ],
};

const emptyForm = (defaultRole) => ({ employeeId: "", employeeName: "", email: "", phoneNumber: "", role: defaultRole });

export default function RegisterStaff() {
  const { user } = useAuth();
  const creatableRoles = CREATABLE_ROLES_BY_CREATOR[user?.role] || [];
  const [form, setForm] = useState(emptyForm(creatableRoles[0]?.value || ""));
  const [successMessage, setSuccessMessage] = useState("");
  const [error, setError] = useState("");

  const update = (field) => (e) => setForm((f) => ({ ...f, [field]: e.target.value }));

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setSuccessMessage("");
    try {
      const res = await registerStaff({
        username: form.employeeId,
        full_name: form.employeeName,
        email: form.email,
        phone_number: form.phoneNumber || null,
        role: form.role,
      });
      if (res.success) {
        setSuccessMessage(`${form.employeeId} has been registered. Their login credentials have been sent to ${form.email}.`);
        setForm(emptyForm(creatableRoles[0]?.value || ""));
      } else {
        setError(res.message);
      }
    } catch (err) {
      setError(err.response?.data?.message || "Could not register staff member.");
    }
  };

  return (
    <div className="page-narrow">
      <div className="card">
        <h1>Register Staff</h1>
        <p style={{ color: "var(--color-text-light)", marginBottom: 16 }}>Admin portal — register staff</p>
        {error && <div className="alert alert-error">{error}</div>}
        {successMessage && <div className="alert alert-success">{successMessage}</div>}
        <form onSubmit={handleSubmit}>
          <div className="field">
            <label>Employee ID</label>
            <input value={form.employeeId} onChange={update("employeeId")} placeholder="e.g. EMP001" required />
          </div>
          <div className="field">
            <label>Employee Name</label>
            <input value={form.employeeName} onChange={update("employeeName")} placeholder="e.g. John Doe" required />
          </div>
          <div className="field">
            <label>Email Address</label>
            <input type="email" value={form.email} onChange={update("email")} placeholder="name@company.com" required />
          </div>
          <div className="field">
            <label>Phone Number</label>
            <input value={form.phoneNumber} onChange={update("phoneNumber")} placeholder="e.g. +1234567890" />
          </div>
          <div className="field">
            <label>Assign Role</label>
            <select value={form.role} onChange={update("role")}>
              {creatableRoles.map((r) => (
                <option key={r.value} value={r.value}>
                  {r.label}
                </option>
              ))}
            </select>
          </div>
          <button className="btn btn-primary" type="submit" style={{ width: "100%" }}>
            Register Staff
          </button>
        </form>
      </div>
    </div>
  );
}
