import { useState } from "react";
import { registerCustomer } from "../../api/authApi";

const emptyForm = { fullName: "", registrationNumber: "", email: "", phoneNumber: "" };

export default function RegisterCustomer() {
  const [form, setForm] = useState(emptyForm);
  const [successMessage, setSuccessMessage] = useState("");
  const [error, setError] = useState("");

  const update = (field) => (e) => setForm((f) => ({ ...f, [field]: e.target.value }));

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setSuccessMessage("");
    try {
      const res = await registerCustomer({
        full_name: form.fullName,
        registration_number: form.registrationNumber,
        email: form.email,
        phone_number: form.phoneNumber || null,
      });
      if (res.success) {
        setSuccessMessage(res.message);
        setForm(emptyForm);
      } else {
        setError(res.message);
      }
    } catch (err) {
      setError(err.response?.data?.message || "Could not register customer.");
    }
  };

  return (
    <div className="page-narrow">
      <div className="card">
        <h1>Register Customer</h1>
        <p style={{ color: "var(--color-text-light)", marginBottom: 16 }}>Enter customer details to create an account</p>
        {error && <div className="alert alert-error">{error}</div>}
        {successMessage && <div className="alert alert-success">{successMessage}</div>}
        <form onSubmit={handleSubmit}>
          <div className="field">
            <label>Full Name</label>
            <input value={form.fullName} onChange={update("fullName")} placeholder="e.g. Jane Smith" required />
          </div>
          <div className="field">
            <label>Registration / Reference Number</label>
            <input
              value={form.registrationNumber}
              onChange={update("registrationNumber")}
              placeholder="e.g. a national ID or business registration number"
              required
            />
          </div>
          <div className="field">
            <label>Email Address</label>
            <input type="email" value={form.email} onChange={update("email")} placeholder="customer@example.com" required />
          </div>
          <div className="field">
            <label>Phone Number</label>
            <input value={form.phoneNumber} onChange={update("phoneNumber")} placeholder="e.g. +1234567890" />
          </div>
          <button className="btn btn-primary" type="submit" style={{ width: "100%" }}>
            Register Customer
          </button>
        </form>
      </div>
    </div>
  );
}
