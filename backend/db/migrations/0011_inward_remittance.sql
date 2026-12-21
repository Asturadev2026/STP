-- Inward remittance (mock MT103 / MT910 / MT942 flow).

CREATE TABLE inward_payments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    reference text NOT NULL,
    value_date date NOT NULL,
    currency text NOT NULL,
    amount numeric(18, 2) NOT NULL,
    sender_name text NOT NULL,
    sender_country text,
    sender_bank_bic text,
    beneficiary_account text NOT NULL,
    beneficiary_name text NOT NULL,
    purpose text,
    charges text NOT NULL DEFAULT 'OUR',
    mt103_text text NOT NULL,
    status text NOT NULL DEFAULT 'AWAITING_COVER',
    credited_account_id text,
    posting_ref text,
    name_score integer,
    name_reasons jsonb,
    check_results jsonb,
    review_reasons jsonb,
    decided_by uuid REFERENCES users(id),
    decided_at timestamptz,
    rejection_reason text,
    created_by uuid REFERENCES users(id),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX idx_inward_payments_reference ON inward_payments (lower(reference));
CREATE INDEX idx_inward_payments_status ON inward_payments (status);

CREATE TABLE inward_covers (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    message_type text NOT NULL,            -- MT910 | MT942
    cover_reference text,                  -- :20: of an MT910, or the bank ref on an MT942 line
    related_reference text NOT NULL,       -- :21: of an MT910 / customer ref on an MT942 line
    amount numeric(18, 2) NOT NULL,
    currency text NOT NULL,
    value_date date NOT NULL,
    raw_text text NOT NULL,
    payment_id uuid REFERENCES inward_payments(id),
    received_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_inward_covers_related ON inward_covers (lower(related_reference));
CREATE INDEX idx_inward_covers_payment ON inward_covers (payment_id);

CREATE TABLE inward_events (
    id bigserial PRIMARY KEY,
    payment_id uuid NOT NULL REFERENCES inward_payments(id),
    event text NOT NULL,
    details text,
    actor text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_inward_events_payment ON inward_events (payment_id, id);

-- Mock core banking: our account at the partner (nostro) bank, one balance per currency,
-- plus an idempotent posting ledger (one posting per inward payment, never two).
CREATE TABLE mock_nostro_accounts (
    currency text PRIMARY KEY,
    balance numeric(18, 2) NOT NULL
);

CREATE TABLE mock_inward_postings (
    posting_ref text PRIMARY KEY,
    payment_ref text NOT NULL UNIQUE,
    account_id text NOT NULL,
    currency text NOT NULL,
    amount numeric(18, 2) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

INSERT INTO system_config (key, value, description) VALUES
    ('inward_name_match_threshold', '90', 'Minimum beneficiary name match score (0-100) for an inward payment to auto-credit');
