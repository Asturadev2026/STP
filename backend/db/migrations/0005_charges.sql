-- Charge rules: commission + SWIFT fee + overseas correspondent fee.
-- Amounts are always expressed "in reference currency" (system_config.reference_currency),
-- never baked into column names/values for a specific bank's currency or GL chart.
CREATE TABLE charge_rules (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    currency text NOT NULL,
    customer_segment text NOT NULL DEFAULT 'RETAIL',
    charge_option text NOT NULL DEFAULT 'OUR' CHECK (charge_option IN ('OUR', 'SHA')),
    commission_fixed_amount numeric(18, 4) NOT NULL DEFAULT 0,
    commission_pct numeric(9, 6) NOT NULL DEFAULT 0,
    commission_min_amount numeric(18, 4) NOT NULL DEFAULT 0,
    commission_max_amount numeric(18, 4),
    commission_gl_account text,
    swift_fee_amount numeric(18, 4) NOT NULL DEFAULT 0,
    swift_fee_gl_account text,
    overseas_fee_fixed numeric(18, 4) NOT NULL DEFAULT 0,
    overseas_fee_pct numeric(9, 6) NOT NULL DEFAULT 0,
    overseas_fee_min numeric(18, 4) NOT NULL DEFAULT 0,
    overseas_fee_gl_account text,
    is_percentage boolean NOT NULL DEFAULT false,
    effective_from date NOT NULL DEFAULT current_date,
    effective_to date,
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid REFERENCES users(id),
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE charge_tiers (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    charge_rule_id uuid NOT NULL REFERENCES charge_rules(id) ON DELETE CASCADE,
    amount_from numeric(18, 2) NOT NULL,
    amount_to numeric(18, 2),
    charge_amount numeric(18, 4) NOT NULL
);

CREATE TABLE charge_history (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_row_id uuid REFERENCES bulk_payment_job_rows(id),
    charge_rule_id uuid REFERENCES charge_rules(id),
    calculated_amount numeric(18, 4) NOT NULL,
    breakdown jsonb,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX idx_charge_rules_currency_segment ON charge_rules(currency, customer_segment, is_active);

INSERT INTO charge_rules (currency, customer_segment, charge_option, commission_fixed_amount, commission_pct, commission_min_amount, commission_max_amount, swift_fee_amount, overseas_fee_fixed, overseas_fee_pct, overseas_fee_min, is_percentage)
VALUES
    ('USD', 'RETAIL', 'OUR', 10, 0.001, 10, 100, 15, 20, 0.0005, 5, true),
    ('EUR', 'RETAIL', 'OUR', 10, 0.001, 10, 100, 15, 20, 0.0005, 5, true),
    ('GBP', 'RETAIL', 'OUR', 10, 0.001, 10, 100, 15, 20, 0.0005, 5, true);
