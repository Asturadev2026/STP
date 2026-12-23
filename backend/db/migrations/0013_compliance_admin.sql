-- Admin-managed compliance rulebook: audit trail, and an active flag on reason codes.
ALTER TABLE compliance_decision_codes ADD COLUMN is_active boolean NOT NULL DEFAULT true;

CREATE TABLE compliance_rulebook_audit (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    entity text NOT NULL,         -- AML_RULE | COUNTRY | WATCHLIST | SETTING | DECISION_CODE
    entity_key text NOT NULL,
    action text NOT NULL,         -- CREATE | UPDATE | DELETE | ENABLE | DISABLE
    before_value jsonb,
    after_value jsonb,
    changed_by uuid REFERENCES users(id),
    changed_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_rulebook_audit_at ON compliance_rulebook_audit(changed_at DESC);
