import { useEffect, useState } from "react";
import * as api from "../../api/complianceAdminApi";
import Field from "../../components/Field/Field";
import { usePagination } from "../../components/Pagination/Pagination";
import { useToast } from "../../context/ToastContext";
import { getErrorMessage } from "../../utils/apiError";

const TABS = [
  ["rules", "AML rules"],
  ["countries", "Country risk"],
  ["watchlist", "Watchlist"],
  ["settings", "Settings"],
  ["codes", "Reason codes"],
  ["history", "Change history"],
];
const RATING_BADGE = { LOW: "badge-success", MEDIUM: "badge-warning", HIGH: "badge-error", PROHIBITED: "badge-error" };
const hint = { fontSize: "var(--font-size-xs)", color: "var(--color-text-light)" };
const emptyMsg = (cols, text) => (
  <tr>
    <td colSpan={cols} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
      {text}
    </td>
  </tr>
);

// Runs an API call, toasts the outcome and reloads. Keeps every tab's handlers one-liners.
function useAct(reload) {
  const { showToast } = useToast();
  return async (fn, okMessage) => {
    try {
      const res = await fn();
      showToast(res?.message || okMessage, "success");
      await reload();
      return true;
    } catch (err) {
      showToast(getErrorMessage(err, "Could not save the change."), "error");
      return false;
    }
  };
}

// ---------------------------------------------------------------- AML rules
function RulesTab() {
  const [rows, setRows] = useState([]);
  const [draft, setDraft] = useState({}); // code -> score being typed
  const load = () => api.getRules().then(setRows).catch(() => setRows([]));
  useEffect(() => { load(); }, []);
  const act = useAct(load);
  const score = (r) => (draft[r.rule_code] ?? r.score);
  return (
    <div className="card">
      <p style={hint}>Switch a rule off to stop it firing, or change how many points it adds to a payment&apos;s risk score. A payment scoring 30+ goes to the RM for review; 60+ is High.</p>
      <div className="table-wrap">
        <table className="data-table">
          <thead><tr><th>Rule</th><th>What it checks</th><th>Severity</th><th>Score</th><th>Reference</th><th>Status</th><th>Actions</th></tr></thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.rule_code}>
                <td><strong>{r.rule_name}</strong><div style={hint}>{r.rule_code}</div></td>
                <td>{r.description}</td>
                <td><span className={`badge ${r.severity === "HIGH" ? "badge-error" : r.severity === "MEDIUM" ? "badge-warning" : "badge-neutral"}`}>{r.severity}</span></td>
                <td><input type="number" min="0" max="200" aria-label={`Score for ${r.rule_name}`} style={{ width: 80 }} value={score(r)} onChange={(e) => setDraft({ ...draft, [r.rule_code]: e.target.value })} /></td>
                <td style={hint}>{r.regulation}</td>
                <td><span className={`badge ${r.is_active ? "badge-success" : "badge-neutral"}`}>{r.is_active ? "On" : "Off"}</span></td>
                <td className="actions-cell">
                  <div className="row-actions">
                    <button className="btn btn-primary btn-sm" disabled={Number(score(r)) === r.score} onClick={() => act(() => api.updateRule(r.rule_code, { score: Number(score(r)), is_active: r.is_active }).then(() => setDraft((d) => { const n = { ...d }; delete n[r.rule_code]; return n; })), "Rule updated.")}>Save score</button>
                    <button className="btn btn-secondary btn-sm" onClick={() => act(() => api.updateRule(r.rule_code, { score: r.score, is_active: !r.is_active }), r.is_active ? "Rule switched off." : "Rule switched on.")}>{r.is_active ? "Turn off" : "Turn on"}</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && emptyMsg(7, "No rules.")}
          </tbody>
        </table>
      </div>
    </div>
  );
}

// ---------------------------------------------------------------- Country risk
const BLANK_COUNTRY = { country_code: "", country_name: "", risk_rating: "MEDIUM", risk_score: 10, rationale: "" };
function CountriesTab() {
  const [rows, setRows] = useState([]);
  const [form, setForm] = useState(null); // { ...country, isNew }
  const load = () => api.getCountries().then(setRows).catch(() => setRows([]));
  useEffect(() => { load(); }, []);
  const act = useAct(load);
  const { pageItems, pagination } = usePagination(rows);
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value });
  const save = async () => {
    const ok = await act(() => api.saveCountry(form.country_code, { country_name: form.country_name, risk_rating: form.risk_rating, risk_score: Number(form.risk_score), rationale: form.rationale }), "Country saved.");
    if (ok) setForm(null);
  };
  return (
    <div className="card">
      <div className="flex-between" style={{ marginBottom: 8 }}>
        <p style={{ ...hint, margin: 0 }}>Payments to a High or Prohibited country add the score below. Low and Medium countries are listed for reference.</p>
        <button className="btn btn-primary btn-sm" onClick={() => setForm({ ...BLANK_COUNTRY, isNew: true })}>Add country</button>
      </div>
      {form && (
        <div className="decision-form" style={{ marginBottom: 12 }}>
          <strong>{form.isNew ? "Add a country" : `Edit ${form.country_name}`}</strong>
          <div className="form-grid">
            <Field label="Country code (2 letters)"><input maxLength={2} disabled={!form.isNew} value={form.country_code} onChange={set("country_code")} placeholder="MU" /></Field>
            <Field label="Country name"><input value={form.country_name} onChange={set("country_name")} /></Field>
            <Field label="Risk rating">
              <select value={form.risk_rating} onChange={set("risk_rating")}>
                {["LOW", "MEDIUM", "HIGH", "PROHIBITED"].map((r) => <option key={r}>{r}</option>)}
              </select>
            </Field>
            <Field label="Score (0-200)"><input type="number" min="0" max="200" value={form.risk_score} onChange={set("risk_score")} /></Field>
          </div>
          <Field label="Reason shown to the RM"><input value={form.rationale || ""} onChange={set("rationale")} placeholder="Why this country carries this rating" /></Field>
          <div className="row-actions">
            <button className="btn btn-primary" disabled={!form.country_code || !form.country_name} onClick={save}>Save</button>
            <button className="btn btn-secondary" onClick={() => setForm(null)}>Cancel</button>
          </div>
        </div>
      )}
      <div className="table-wrap">
        <table className="data-table">
          <thead><tr><th>Code</th><th>Country</th><th>Rating</th><th>Score</th><th>Reason</th><th>Actions</th></tr></thead>
          <tbody>
            {pageItems.map((c) => (
              <tr key={c.country_code}>
                <td className="nowrap">{c.country_code}</td>
                <td>{c.country_name}</td>
                <td><span className={`badge ${RATING_BADGE[c.risk_rating]}`}>{c.risk_rating}</span></td>
                <td>{c.risk_score}</td>
                <td style={hint}>{c.rationale}</td>
                <td className="actions-cell">
                  <div className="row-actions">
                    <button className="btn btn-secondary btn-sm" onClick={() => setForm({ ...c })}>Edit</button>
                    <button className="btn btn-danger btn-sm" onClick={() => window.confirm(`Remove ${c.country_name} from the risk list?`) && act(() => api.deleteCountry(c.country_code), "Country removed.")}>Remove</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && emptyMsg(6, "No countries.")}
          </tbody>
        </table>
      </div>
      {pagination}
    </div>
  );
}

// ---------------------------------------------------------------- Watchlist
const BLANK_WL = { entity_name: "", entity_type: "INDIVIDUAL", category: "SANCTION", list_source: "", country: "", aliases: "", dob_or_reg: "", listed_date: "", risk_score: 50, summary: "", is_active: true };
function WatchlistTab() {
  const [rows, setRows] = useState([]);
  const [form, setForm] = useState(null);
  const [q, setQ] = useState("");
  const load = () => api.getWatchlist().then(setRows).catch(() => setRows([]));
  useEffect(() => { load(); }, []);
  const act = useAct(load);
  const shown = rows.filter((r) => !q || [r.entity_name, ...(r.aliases || [])].some((n) => n.toLowerCase().includes(q.toLowerCase())));
  const { pageItems, pagination } = usePagination(shown);
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value });
  const toBody = (f) => ({
    entity_name: f.entity_name, entity_type: f.entity_type, category: f.category, list_source: f.list_source, country: f.country || null,
    aliases: String(f.aliases || "").split(",").map((a) => a.trim()).filter(Boolean), dob_or_reg: f.dob_or_reg || null,
    listed_date: f.listed_date || null, risk_score: Number(f.risk_score), summary: f.summary || null, is_active: f.is_active,
  });
  const save = async () => {
    const ok = await act(() => (form.wc_ref ? api.updateWatchlist(form.wc_ref, toBody(form)) : api.createWatchlist(toBody(form))), "Watchlist entry saved.");
    if (ok) setForm(null);
  };
  const edit = (r) => setForm({ ...r, aliases: (r.aliases || []).join(", "), country: r.country || "", dob_or_reg: r.dob_or_reg || "", summary: r.summary || "", listed_date: r.listed_date ? r.listed_date.slice(0, 10) : "" });
  return (
    <div className="card">
      <div className="flex-between" style={{ marginBottom: 8 }}>
        <p style={{ ...hint, margin: 0 }}>Payment beneficiaries are matched against these names and aliases. Disabled entries are ignored.</p>
        <button className="btn btn-primary btn-sm" onClick={() => setForm({ ...BLANK_WL })}>Add entry</button>
      </div>
      {form && (
        <div className="decision-form" style={{ marginBottom: 12 }}>
          <strong>{form.wc_ref ? `Edit ${form.entity_name}` : "Add a watchlist entry"}</strong>
          <div className="form-grid">
            <Field label="Name"><input value={form.entity_name} onChange={set("entity_name")} /></Field>
            <Field label="Type"><select value={form.entity_type} onChange={set("entity_type")}>{["INDIVIDUAL", "ENTITY", "VESSEL"].map((t) => <option key={t}>{t}</option>)}</select></Field>
            <Field label="Category"><select value={form.category} onChange={set("category")}>{["SANCTION", "PEP", "ADVERSE_MEDIA", "LAW_ENFORCEMENT", "SOE", "REG_ENFORCEMENT"].map((t) => <option key={t} value={t}>{t.replace(/_/g, " ")}</option>)}</select></Field>
            <Field label="List source"><input value={form.list_source} onChange={set("list_source")} placeholder="e.g. OFAC SDN" /></Field>
            <Field label="Country (2 letters)"><input maxLength={2} value={form.country} onChange={set("country")} /></Field>
            <Field label="Risk score (0-200)"><input type="number" min="0" max="200" value={form.risk_score} onChange={set("risk_score")} /></Field>
            <Field label="Date of birth / registration"><input value={form.dob_or_reg} onChange={set("dob_or_reg")} /></Field>
            <Field label="Listed on"><input type="date" value={form.listed_date} onChange={set("listed_date")} /></Field>
          </div>
          <Field label="Aliases (comma separated)"><input value={form.aliases} onChange={set("aliases")} placeholder="K. Smith, Karl Smyth" /></Field>
          <Field label="Why they are listed"><textarea rows={2} value={form.summary} onChange={set("summary")} /></Field>
          <label className="check-row"><input type="checkbox" checked={form.is_active} onChange={(e) => setForm({ ...form, is_active: e.target.checked })} /> Active</label>
          <div className="row-actions">
            <button className="btn btn-primary" disabled={!form.entity_name || !form.list_source} onClick={save}>Save</button>
            <button className="btn btn-secondary" onClick={() => setForm(null)}>Cancel</button>
          </div>
        </div>
      )}
      <Field label="Search by name or alias" style={{ maxWidth: 320 }}><input value={q} onChange={(e) => setQ(e.target.value)} /></Field>
      <div className="table-wrap">
        <table className="data-table">
          <thead><tr><th>Name</th><th>Category</th><th>List</th><th>Country</th><th>Score</th><th>Status</th><th>Actions</th></tr></thead>
          <tbody>
            {pageItems.map((r) => (
              <tr key={r.wc_ref}>
                <td><strong>{r.entity_name}</strong><div style={hint}>{r.wc_ref}{r.aliases?.length ? ` · aka ${r.aliases.join(", ")}` : ""}</div></td>
                <td>{r.category.replace(/_/g, " ")}</td>
                <td>{r.list_source}</td>
                <td>{r.country || "—"}</td>
                <td>{r.risk_score}</td>
                <td><span className={`badge ${r.is_active ? "badge-success" : "badge-neutral"}`}>{r.is_active ? "Active" : "Disabled"}</span></td>
                <td className="actions-cell">
                  <div className="row-actions">
                    <button className="btn btn-secondary btn-sm" onClick={() => edit(r)}>Edit</button>
                    <button className="btn btn-secondary btn-sm" onClick={() => act(() => api.updateWatchlist(r.wc_ref, { ...toBody({ ...r, aliases: (r.aliases || []).join(","), listed_date: r.listed_date ? r.listed_date.slice(0, 10) : "" }), is_active: !r.is_active }), r.is_active ? "Entry disabled." : "Entry enabled.")}>{r.is_active ? "Disable" : "Enable"}</button>
                    <button className="btn btn-danger btn-sm" onClick={() => window.confirm(`Remove ${r.entity_name} from the watchlist?`) && act(() => api.deleteWatchlist(r.wc_ref), "Entry removed.")}>Remove</button>
                  </div>
                </td>
              </tr>
            ))}
            {shown.length === 0 && emptyMsg(7, "No entries.")}
          </tbody>
        </table>
      </div>
      {pagination}
    </div>
  );
}

// ---------------------------------------------------------------- Settings
function SettingsTab() {
  const [s, setS] = useState(null);
  const load = () => api.getSettings().then((d) => setS({ reporting_threshold: d.reporting_threshold, name_confirmed_score: d.name_confirmed_score, name_potential_score: d.name_potential_score }));
  useEffect(() => { load(); }, []);
  const act = useAct(load);
  if (!s) return <div className="card">Loading…</div>;
  const set = (k) => (e) => setS({ ...s, [k]: e.target.value });
  return (
    <div className="card" style={{ maxWidth: 640 }}>
      <Field label="Reporting threshold (home currency)">
        <input type="number" min="1" value={s.reporting_threshold} onChange={set("reporting_threshold")} />
        <div style={hint}>A single payment above this is flagged as high value. A payment within 5% below it is flagged as possible structuring.</div>
      </Field>
      <Field label="Confirmed watchlist match from (50-100)">
        <input type="number" min="50" max="100" value={s.name_confirmed_score} onChange={set("name_confirmed_score")} />
        <div style={hint}>A name this similar to a listed entity counts as a confirmed match.</div>
      </Field>
      <Field label="Potential watchlist match from (30-100)">
        <input type="number" min="30" max="100" value={s.name_potential_score} onChange={set("name_potential_score")} />
        <div style={hint}>Must be lower than the confirmed score. Anything below this is treated as no match.</div>
      </Field>
      <button className="btn btn-primary" onClick={() => act(() => api.saveSettings({ reporting_threshold: Number(s.reporting_threshold), name_confirmed_score: Number(s.name_confirmed_score), name_potential_score: Number(s.name_potential_score) }), "Settings saved.")}>Save settings</button>
    </div>
  );
}

// ---------------------------------------------------------------- Reason codes
function CodesTab() {
  const [rows, setRows] = useState([]);
  const [form, setForm] = useState(null);
  const load = () => api.getCodes().then(setRows).catch(() => setRows([]));
  useEffect(() => { load(); }, []);
  const act = useAct(load);
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value });
  const save = async () => {
    const body = { code: form.code, label: form.label, outcome: form.outcome, guidance: form.guidance, is_active: form.is_active, sort_order: Number(form.sort_order) };
    const ok = await act(() => (form.isNew ? api.createCode(body) : api.updateCode(form.code, body)), "Reason code saved.");
    if (ok) setForm(null);
  };
  return (
    <div className="card">
      <div className="flex-between" style={{ marginBottom: 8 }}>
        <p style={{ ...hint, margin: 0 }}>The RM must pick one of these when approving or rejecting a flagged payment. Approve codes only appear for approvals, reject codes for rejections.</p>
        <button className="btn btn-primary btn-sm" onClick={() => setForm({ isNew: true, code: "", label: "", outcome: "APPROVE", guidance: "", is_active: true, sort_order: 100 })}>Add code</button>
      </div>
      {form && (
        <div className="decision-form" style={{ marginBottom: 12 }}>
          <strong>{form.isNew ? "Add a reason code" : `Edit ${form.code}`}</strong>
          <div className="form-grid">
            <Field label="Code"><input disabled={!form.isNew} value={form.code} onChange={set("code")} placeholder="DR-A07" /></Field>
            <Field label="Used for"><select disabled={!form.isNew} value={form.outcome} onChange={set("outcome")}><option value="APPROVE">Approving</option><option value="REJECT">Rejecting</option></select></Field>
            <Field label="Order"><input type="number" value={form.sort_order} onChange={set("sort_order")} /></Field>
          </div>
          <Field label="Label"><input value={form.label} onChange={set("label")} /></Field>
          <Field label="Guidance shown to the RM"><input value={form.guidance || ""} onChange={set("guidance")} /></Field>
          <label className="check-row"><input type="checkbox" checked={form.is_active} onChange={(e) => setForm({ ...form, is_active: e.target.checked })} /> Active</label>
          <div className="row-actions">
            <button className="btn btn-primary" disabled={!form.code || !form.label} onClick={save}>Save</button>
            <button className="btn btn-secondary" onClick={() => setForm(null)}>Cancel</button>
          </div>
        </div>
      )}
      <div className="table-wrap">
        <table className="data-table">
          <thead><tr><th>Code</th><th>Used for</th><th>Label</th><th>Guidance</th><th>Status</th><th>Actions</th></tr></thead>
          <tbody>
            {rows.map((c) => (
              <tr key={c.code}>
                <td className="nowrap">{c.code}</td>
                <td><span className={`badge ${c.outcome === "APPROVE" ? "badge-success" : "badge-error"}`}>{c.outcome === "APPROVE" ? "Approve" : "Reject"}</span></td>
                <td>{c.label}</td>
                <td style={hint}>{c.guidance}</td>
                <td><span className={`badge ${c.is_active ? "badge-success" : "badge-neutral"}`}>{c.is_active ? "Active" : "Disabled"}</span></td>
                <td className="actions-cell">
                  <div className="row-actions">
                    <button className="btn btn-secondary btn-sm" onClick={() => setForm({ ...c })}>Edit</button>
                    <button className="btn btn-secondary btn-sm" onClick={() => act(() => api.updateCode(c.code, { label: c.label, outcome: c.outcome, guidance: c.guidance, is_active: !c.is_active, sort_order: c.sort_order }), c.is_active ? "Code disabled." : "Code enabled.")}>{c.is_active ? "Disable" : "Enable"}</button>
                    <button className="btn btn-danger btn-sm" onClick={() => window.confirm(`Delete ${c.code}?`) && act(() => api.deleteCode(c.code), "Code deleted.")}>Delete</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && emptyMsg(6, "No reason codes.")}
          </tbody>
        </table>
      </div>
    </div>
  );
}

// ---------------------------------------------------------------- Change history
const ENTITY_LABEL = { AML_RULE: "AML rule", COUNTRY: "Country", WATCHLIST: "Watchlist", SETTING: "Settings", DECISION_CODE: "Reason code" };
function summarise(v) {
  if (v == null) return "—";
  return Object.entries(v).filter(([, x]) => x !== null && x !== "" && !(Array.isArray(x) && x.length === 0)).map(([k, x]) => `${k.replace(/_/g, " ")}: ${Array.isArray(x) ? x.join(", ") : x}`).join(" · ");
}
function HistoryTab() {
  const [rows, setRows] = useState([]);
  const [entity, setEntity] = useState("");
  useEffect(() => { api.getAudit(entity).then(setRows).catch(() => setRows([])); }, [entity]);
  const { pageItems, pagination } = usePagination(rows);
  return (
    <div className="card">
      <Field label="Show" style={{ maxWidth: 240 }}>
        <select value={entity} onChange={(e) => setEntity(e.target.value)}>
          <option value="">All changes</option>
          {Object.entries(ENTITY_LABEL).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
        </select>
      </Field>
      <div className="table-wrap">
        <table className="data-table">
          <thead><tr><th>When</th><th>Who</th><th>What</th><th>Change</th><th>Before</th><th>After</th></tr></thead>
          <tbody>
            {pageItems.map((a) => (
              <tr key={a.id}>
                <td className="nowrap">{new Date(a.changed_at).toLocaleString()}</td>
                <td>{a.changed_by_name || "—"}</td>
                <td>{ENTITY_LABEL[a.entity] || a.entity}<div style={hint}>{a.entity_key}</div></td>
                <td><span className="badge badge-neutral">{a.action}</span></td>
                <td style={hint} className="wrap-anywhere">{summarise(a.before_value)}</td>
                <td style={hint} className="wrap-anywhere">{summarise(a.after_value)}</td>
              </tr>
            ))}
            {rows.length === 0 && emptyMsg(6, "No changes recorded yet.")}
          </tbody>
        </table>
      </div>
      {pagination}
    </div>
  );
}

export default function ComplianceRulebook() {
  const [tab, setTab] = useState("rules");
  return (
    <div className="page">
      <h1>Compliance Rulebook</h1>
      <p style={{ ...hint, marginBottom: 16, fontSize: "var(--font-size-sm)" }}>
        The rules, lists and limits used to screen every payment. A change applies to payments submitted from now on; payments already screened keep their result. Every change is recorded in Change history.
      </p>
      <div className="row-actions" style={{ marginBottom: 16, flexWrap: "wrap" }}>
        {TABS.map(([k, label]) => (
          <button key={k} className={`btn ${tab === k ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab(k)}>{label}</button>
        ))}
      </div>
      {tab === "rules" && <RulesTab />}
      {tab === "countries" && <CountriesTab />}
      {tab === "watchlist" && <WatchlistTab />}
      {tab === "settings" && <SettingsTab />}
      {tab === "codes" && <CodesTab />}
      {tab === "history" && <HistoryTab />}
    </div>
  );
}
