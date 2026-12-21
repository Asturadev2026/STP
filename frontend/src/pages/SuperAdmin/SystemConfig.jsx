import { useEffect, useState } from "react";
import { getConfig, setMaintenance, updateConfig } from "../../api/superAdminApi";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";

const SECURITY_SETTING_KEYS = [
  { key: "password_expiry_days", label: "Password Expiry Days" },
  { key: "max_failed_attempts", label: "Max Failed Login Attempts" },
  { key: "otp_expiry_minutes", label: "OTP Expiry Minutes" },
  { key: "temp_password_expiry_hours", label: "Temp Password Expiry Hours" },
  { key: "session_timeout_minutes", label: "Session Timeout Minutes" },
];

const OTHER_SETTING_KEYS = [
  { key: "approval_expiry_hours", label: "Payment Approval Expiry (hours)" },
  { key: "payment_team_notification_emails", label: "Payment-Team Notification Emails" },
  { key: "inward_name_match_threshold", label: "Inward Name Match Threshold (0-100)" },
];

function parseValue(raw) {
  try {
    return JSON.parse(raw);
  } catch {
    return raw;
  }
}

// Raw text form, used to pre-fill the edit box (so arrays round-trip as JSON).
function displayValue(raw) {
  const parsed = parseValue(raw);
  return typeof parsed === "object" ? JSON.stringify(parsed) : String(parsed);
}

// Human-readable form for the table cell: lists read as comma-separated text and an empty
// list says so, instead of showing a bare "[]".
function readableValue(raw) {
  const parsed = parseValue(raw);
  if (Array.isArray(parsed)) return parsed.length ? parsed.join(", ") : "None configured";
  return typeof parsed === "object" ? JSON.stringify(parsed) : String(parsed);
}

export default function SystemConfig() {
  const [config, setConfig] = useState([]);
  const [editingKey, setEditingKey] = useState(null);
  const [editValue, setEditValue] = useState("");
  const { showToast } = useToast();

  const load = () => getConfig().then(setConfig).catch(() => setConfig([]));

  useEffect(() => {
    load();
  }, []);

  const byKey = (key) => config.find((c) => c.key === key);

  const startEdit = (key) => {
    setEditingKey(key);
    setEditValue(displayValue(byKey(key)?.value ?? ""));
  };

  const handleSave = async (key) => {
    try {
      let value;
      try {
        value = JSON.parse(editValue);
      } catch {
        value = editValue;
      }
      await updateConfig(key, value);
      showToast(`${key} updated.`, "success");
      setEditingKey(null);
      load();
    } catch (err) {
      showToast(getErrorMessage(err, "Could not update config."), "error");
    }
  };

  const handleMaintenanceToggle = async (enabled) => {
    const result = await setMaintenance(enabled, enabled ? "Scheduled maintenance in progress." : null);
    showToast(result.message, result.success ? "success" : "error");
    load();
  };

  const maintenanceOn = parseValue(byKey("maintenance_mode")?.value ?? "false") === true;

  const renderRow = ({ key, label }) => {
    const setting = byKey(key);
    if (!setting) return null;
    const isEditing = editingKey === key;
    return (
      <tr key={key}>
        <td>{label}</td>
        <td>
          {isEditing ? (
            <input
              aria-label={`Edit ${label}`}
              value={editValue}
              onChange={(e) => setEditValue(e.target.value)}
              style={{ width: 200, padding: "4px 8px", border: "1px solid var(--color-border)", borderRadius: 6 }}
              autoFocus
            />
          ) : (
            readableValue(setting.value)
          )}
        </td>
        <td>
          {isEditing ? (
            <div className="row-actions">
              <button className="btn btn-primary btn-sm" onClick={() => handleSave(key)}>Save</button>
              <button className="btn btn-secondary btn-sm" onClick={() => setEditingKey(null)}>Cancel</button>
            </div>
          ) : (
            <button className="btn btn-secondary btn-sm" onClick={() => startEdit(key)}>Edit</button>
          )}
        </td>
      </tr>
    );
  };

  return (
    <div className="page">
      <h1>System Configuration</h1>

      <div className="card">
        <h3>Security Settings</h3>
        <div className="table-wrap"><table className="data-table settings-table">
          <thead>
            <tr>
              <th>Setting</th>
              <th>Current Value</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>{SECURITY_SETTING_KEYS.map(renderRow)}</tbody>
        </table></div>
      </div>

      <div className="card">
        <h3>Other Settings</h3>
        <div className="table-wrap"><table className="data-table settings-table">
          <thead>
            <tr>
              <th>Setting</th>
              <th>Current Value</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>{OTHER_SETTING_KEYS.map(renderRow)}</tbody>
        </table></div>
      </div>

      <div className="card flex-between">
        <div>
          <strong>Maintenance Mode</strong>
          <div style={{ fontSize: "var(--font-size-sm)", color: "var(--color-text-light)" }}>
            Status: <span className={`badge ${maintenanceOn ? "badge-error" : "badge-neutral"}`}>{maintenanceOn ? "ON" : "OFF"}</span>
          </div>
        </div>
        <button
          className={`btn ${maintenanceOn ? "btn-danger" : "btn-primary"}`}
          onClick={() => handleMaintenanceToggle(!maintenanceOn)}
        >
          {maintenanceOn ? "Disable Maintenance Mode" : "Enable Maintenance Mode"}
        </button>
      </div>
    </div>
  );
}
