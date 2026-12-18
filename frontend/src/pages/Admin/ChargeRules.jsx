import { useEffect, useState } from "react";
import { createChargeRule, deactivateChargeRule, getChargeHistory, getChargeRules } from "../../api/adminApi";
import { useToast } from "../../context/ToastContext";

const emptyFilters = { currency: "", customerSegment: "", chargeOption: "", status: "" };

const emptyForm = {
  currency: "USD",
  customerSegment: "RETAIL",
  chargeOption: "OUR",
  commissionFixedAmount: 10,
  commissionPct: 0.001,
  commissionMinAmount: 10,
  commissionMaxAmount: 100,
  swiftFeeAmount: 15,
  overseasFeeFixed: 20,
  overseasFeePct: 0.0005,
  overseasFeeMin: 5,
  isPercentage: true,
};

export default function ChargeRules() {
  const [tab, setTab] = useState("rules");
  const [rules, setRules] = useState([]);
  const [history, setHistory] = useState([]);
  const [filters, setFilters] = useState(emptyFilters);
  // Currency/segment values that exist in the unfiltered rule list, so those two filters can
  // be dropdowns like Charge Option/Status instead of free-text boxes. Captured once, on the
  // initial unfiltered load, so the options don't shrink as filters narrow the visible list.
  const [filterOptions, setFilterOptions] = useState({ currencies: [], segments: [] });
  const [form, setForm] = useState(emptyForm);
  const [showForm, setShowForm] = useState(false);
  const { showToast } = useToast();

  const load = (activeFilters = filters) => getChargeRules(activeFilters).then(setRules).catch(() => setRules([]));

  useEffect(() => {
    getChargeRules(emptyFilters)
      .then((all) => {
        setRules(all);
        setFilterOptions({
          currencies: [...new Set(all.map((r) => r.currency))].sort(),
          segments: [...new Set(all.map((r) => r.customer_segment))].sort(),
        });
      })
      .catch(() => setRules([]));
  }, []);

  useEffect(() => {
    if (tab === "history" && history.length === 0) {
      getChargeHistory().then(setHistory).catch(() => setHistory([]));
    }
  }, [tab, history.length]);

  const updateFilter = (field) => (e) => setFilters((f) => ({ ...f, [field]: e.target.value }));

  const handleFilterSearch = (e) => {
    e.preventDefault();
    load(filters);
  };

  const handleFilterReset = () => {
    setFilters(emptyFilters);
    load(emptyFilters);
  };

  const update = (field) => (e) => {
    const value = e.target.type === "checkbox" ? e.target.checked : e.target.value;
    setForm((f) => ({ ...f, [field]: value }));
  };

  const handleCreate = async (e) => {
    e.preventDefault();
    try {
      await createChargeRule({
        currency: form.currency,
        customer_segment: form.customerSegment,
        charge_option: form.chargeOption,
        commission_fixed_amount: Number(form.commissionFixedAmount),
        commission_pct: Number(form.commissionPct),
        commission_min_amount: Number(form.commissionMinAmount),
        commission_max_amount: form.commissionMaxAmount ? Number(form.commissionMaxAmount) : null,
        swift_fee_amount: Number(form.swiftFeeAmount),
        overseas_fee_fixed: Number(form.overseasFeeFixed),
        overseas_fee_pct: Number(form.overseasFeePct),
        overseas_fee_min: Number(form.overseasFeeMin),
        is_percentage: !!form.isPercentage,
      });
      showToast("Charge rule created.", "success");
      setShowForm(false);
      setForm(emptyForm);
      load();
    } catch (err) {
      showToast(err.response?.data?.message || "Could not create charge rule.", "error");
    }
  };

  const handleDeactivate = async (id) => {
    await deactivateChargeRule(id);
    showToast("Charge rule deactivated.", "success");
    load();
  };

  return (
    <div className="page">
      <div className="flex-between">
        <h1>Charge Rules Management</h1>
      </div>

      <div className="row-actions" style={{ marginBottom: 16 }}>
        <button className={`btn ${tab === "rules" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("rules")}>
          Charge Rules
        </button>
        <button className={`btn ${tab === "history" ? "btn-primary" : "btn-secondary"}`} onClick={() => setTab("history")}>
          Change History
        </button>
      </div>

      {tab === "rules" && (
        <>
        <form className="card" onSubmit={handleFilterSearch}>
          <h3>Filters</h3>
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(160px, 1fr))", gap: 16 }}>
            <div className="field">
              <label>Currency</label>
              <select value={filters.currency} onChange={updateFilter("currency")}>
                <option value="">All</option>
                {filterOptions.currencies.map((c) => (
                  <option key={c} value={c}>{c}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Segment</label>
              <select value={filters.customerSegment} onChange={updateFilter("customerSegment")}>
                <option value="">All</option>
                {filterOptions.segments.map((c) => (
                  <option key={c} value={c}>{c}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Charge Option</label>
              <select value={filters.chargeOption} onChange={updateFilter("chargeOption")}>
                <option value="">All</option>
                <option value="OUR">OUR</option>
                <option value="SHA">SHA</option>
              </select>
            </div>
            <div className="field">
              <label>Status</label>
              <select value={filters.status} onChange={updateFilter("status")}>
                <option value="">All</option>
                <option value="Active">Active</option>
                <option value="Inactive">Inactive</option>
              </select>
            </div>
          </div>
          <div className="row-actions">
            <button className="btn btn-primary" type="submit">Search</button>
            <button className="btn btn-secondary" type="button" onClick={handleFilterReset}>Clear Filters</button>
            <button className="btn btn-secondary" type="button" style={{ marginLeft: "auto" }} onClick={() => setShowForm((v) => !v)}>
              {showForm ? "Cancel" : "+ Add New Rule"}
            </button>
          </div>
        </form>
        </>
      )}

      {tab === "rules" && showForm && (
        <form className="card" onSubmit={handleCreate}>
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(180px, 1fr))", gap: 16 }}>
            <div className="field">
              <label>Currency</label>
              <input value={form.currency} onChange={update("currency")} required />
            </div>
            <div className="field">
              <label>Customer segment</label>
              <input value={form.customerSegment} onChange={update("customerSegment")} required />
            </div>
            <div className="field">
              <label>Charge option</label>
              <select value={form.chargeOption} onChange={update("chargeOption")}>
                <option value="OUR">OUR</option>
                <option value="SHA">SHA</option>
              </select>
            </div>
            <div className="field">
              <label>Commission fixed (reference ccy)</label>
              <input type="number" step="0.01" value={form.commissionFixedAmount} onChange={update("commissionFixedAmount")} />
            </div>
            <div className="field">
              <label>Commission %</label>
              <input type="number" step="0.0001" value={form.commissionPct} onChange={update("commissionPct")} />
            </div>
            <div className="field">
              <label>Commission min</label>
              <input type="number" step="0.01" value={form.commissionMinAmount} onChange={update("commissionMinAmount")} />
            </div>
            <div className="field">
              <label>Commission max</label>
              <input type="number" step="0.01" value={form.commissionMaxAmount} onChange={update("commissionMaxAmount")} />
            </div>
            <div className="field">
              <label>SWIFT fee</label>
              <input type="number" step="0.01" value={form.swiftFeeAmount} onChange={update("swiftFeeAmount")} />
            </div>
            <div className="field">
              <label>Overseas fee fixed</label>
              <input type="number" step="0.01" value={form.overseasFeeFixed} onChange={update("overseasFeeFixed")} />
            </div>
            <div className="field">
              <label>Overseas fee %</label>
              <input type="number" step="0.0001" value={form.overseasFeePct} onChange={update("overseasFeePct")} />
            </div>
            <div className="field">
              <label>Overseas fee min</label>
              <input type="number" step="0.01" value={form.overseasFeeMin} onChange={update("overseasFeeMin")} />
            </div>
            <div className="field" style={{ flexDirection: "row", alignItems: "center", gap: 8 }}>
              <input type="checkbox" checked={form.isPercentage} onChange={update("isPercentage")} id="isPercentage" />
              <label htmlFor="isPercentage" style={{ marginBottom: 0 }}>Overseas fee is % + min</label>
            </div>
          </div>
          <button className="btn btn-primary" type="submit" style={{ marginTop: 16 }}>
            Create rule
          </button>
        </form>
      )}

      {tab === "rules" && (
      <div className="card">
        <h3>Charge Rules ({rules.length})</h3>
        <div className="table-wrap"><table className="data-table">
          <thead>
            <tr>
              <th>Currency</th>
              <th>Segment</th>
              <th>Option</th>
              <th>Commission</th>
              <th>SWIFT fee</th>
              <th>Overseas fee</th>
              <th>Status</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            {rules.map((r) => (
              <tr key={r.id}>
                <td>{r.currency}</td>
                <td>{r.customer_segment}</td>
                <td>{r.charge_option}</td>
                <td>{r.commission_fixed_amount} + {(r.commission_pct * 100).toFixed(2)}%</td>
                <td>{r.swift_fee_amount}</td>
                <td>{r.overseas_fee_fixed} + {(r.overseas_fee_pct * 100).toFixed(3)}%</td>
                <td>
                  <span className={`badge ${r.is_active ? "badge-success" : "badge-neutral"}`}>
                    {r.is_active ? "Active" : "Inactive"}
                  </span>
                </td>
                <td>
                  {r.is_active && (
                    <button className="btn btn-secondary btn-sm" onClick={() => handleDeactivate(r.id)}>
                      Deactivate
                    </button>
                  )}
                </td>
              </tr>
            ))}
            {rules.length === 0 && (
              <tr>
                <td colSpan={8} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No charge rules found.</td>
              </tr>
            )}
          </tbody>
        </table></div>
      </div>
      )}

      {tab === "history" && (
        <div className="card">
          <h3>Change History ({history.length})</h3>
          <div className="table-wrap"><table className="data-table">
            <thead>
              <tr>
                <th>Currency</th>
                <th>Segment</th>
                <th>Action</th>
                <th>Changed By</th>
                <th>When</th>
              </tr>
            </thead>
            <tbody>
              {history.map((h) => {
                let action = "—";
                try {
                  action = JSON.parse(h.breakdown || "{}").action || "—";
                } catch {
                  // ignore malformed breakdown
                }
                return (
                  <tr key={h.id}>
                    <td>{h.currency || "—"}</td>
                    <td>{h.customer_segment || "—"}</td>
                    <td>{action}</td>
                    <td>{h.changed_by_username || "—"}</td>
                    <td className="nowrap">{new Date(h.created_at).toLocaleString()}</td>
                  </tr>
                );
              })}
              {history.length === 0 && (
                <tr>
                  <td colSpan={5} style={{ textAlign: "center", color: "var(--color-text-light)" }}>No history yet.</td>
                </tr>
              )}
            </tbody>
          </table></div>
        </div>
      )}
    </div>
  );
}
