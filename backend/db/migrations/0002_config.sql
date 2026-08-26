-- System config and reference data.
CREATE TABLE system_config (
    key text PRIMARY KEY,
    value jsonb NOT NULL,
    description text,
    updated_by uuid REFERENCES users(id),
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE currencies (
    code text PRIMARY KEY,
    name text NOT NULL,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE countries (
    code text PRIMARY KEY,
    name text NOT NULL,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE purpose_codes (
    code text PRIMARY KEY,
    description text NOT NULL,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE bic_directory (
    bic text PRIMARY KEY,
    bank_name text NOT NULL,
    country_code text,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE system_health (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    component text NOT NULL,
    status text NOT NULL,
    latency_ms int,
    error_message text,
    checked_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE system_health_alerts (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    component text NOT NULL,
    alert_type text NOT NULL,
    alert_message text,
    recipients jsonb,
    sent_at timestamptz NOT NULL DEFAULT now()
);

INSERT INTO system_config (key, value, description) VALUES
    ('maintenance_mode', 'false', 'When true, non-admin users are blocked from the API'),
    ('password_expiry_days', '90', 'Days before a password must be changed'),
    ('max_failed_attempts', '5', 'Failed login attempts before account lock'),
    ('otp_expiry_minutes', '10', 'OTP validity window'),
    ('otp_max_attempts', '3', 'Max OTP verification attempts before invalidation'),
    ('session_timeout_minutes', '30', 'Idle session timeout'),
    ('home_currency', '"USD"', 'The bank''s home/base currency for commission calculations'),
    ('reference_currency', '"USD"', 'Currency in which min/max commission bands are expressed'),
    ('approval_expiry_hours', '72', 'Hours before a pending payment approval auto-rejects'),
    ('payment_team_notification_emails', '[]', 'Emails notified when a bulk payment needs RM approval');

INSERT INTO currencies (code, name) VALUES
    ('USD', 'US Dollar'), ('EUR', 'Euro'), ('GBP', 'British Pound'), ('AED', 'UAE Dirham');

INSERT INTO countries (code, name) VALUES
    ('US', 'United States'), ('GB', 'United Kingdom'), ('AE', 'United Arab Emirates'), ('SG', 'Singapore');

INSERT INTO purpose_codes (code, description) VALUES
    ('SALARY', 'Salary payment'),
    ('SUPPLIER', 'Supplier / trade payment'),
    ('FAMILY', 'Family support'),
    ('OTHER', 'Other');

INSERT INTO bic_directory (bic, bank_name, country_code) VALUES
    ('CHASUS33XXX', 'JPMorgan Chase Bank', 'US'),
    ('BOFAUS3NXXX', 'Bank of America', 'US'),
    ('DEUTDEFFXXX', 'Deutsche Bank', 'DE'),
    ('HSBCGB2LXXX', 'HSBC UK', 'GB');
