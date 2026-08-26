-- Bulk payment domain: jobs, rows, drafts, documents, approvals, ledger.
CREATE TABLE bulk_payment_jobs (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id),
    remitter_account_id text NOT NULL,
    currency text NOT NULL,
    total_rows int NOT NULL,
    processed_rows int NOT NULL DEFAULT 0,
    success_count int NOT NULL DEFAULT 0,
    failed_count int NOT NULL DEFAULT 0,
    status text NOT NULL DEFAULT 'AWAITING_APPROVAL'
        CHECK (status IN ('AWAITING_APPROVAL', 'PROCESSING', 'COMPLETED', 'FAILED', 'REJECTED', 'EXPIRED')),
    idempotency_key text UNIQUE,
    aml_risk_result jsonb,
    error_message text,
    created_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz
);

CREATE TABLE bulk_payment_job_rows (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id uuid NOT NULL REFERENCES bulk_payment_jobs(id) ON DELETE CASCADE,
    row_index int NOT NULL,
    status text NOT NULL DEFAULT 'QUEUED' CHECK (status IN ('QUEUED', 'SUCCESS', 'FAILED')),
    beneficiary_name text NOT NULL,
    beneficiary_account_id text,
    iban text,
    bic text,
    currency text NOT NULL,
    amount numeric(18, 2) NOT NULL,
    fx_rate numeric(18, 6),
    country_code text,
    purpose_code text,
    charges numeric(18, 2),
    address jsonb,
    intermediary_bank_name text,
    intermediary_bank_bic text,
    remittance_id uuid,
    error_message text,
    processed_at timestamptz,
    UNIQUE (job_id, row_index)
);

CREATE TABLE bulk_payment_drafts (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL UNIQUE REFERENCES users(id),
    payload jsonb NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL DEFAULT (now() + interval '7 days')
);

CREATE TABLE bulk_payment_documents (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id uuid NOT NULL REFERENCES bulk_payment_jobs(id) ON DELETE CASCADE,
    row_index int,
    remittance_id uuid,
    file_name text NOT NULL,
    file_size bigint NOT NULL,
    content_type text,
    storage_backend text NOT NULL DEFAULT 'local',
    storage_key text NOT NULL,
    uploaded_by uuid REFERENCES users(id),
    uploaded_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE payment_approvals (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id uuid NOT NULL UNIQUE REFERENCES bulk_payment_jobs(id) ON DELETE CASCADE,
    approver_role text NOT NULL DEFAULT 'RM',
    status text NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED', 'EXPIRED')),
    requested_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    decided_by uuid REFERENCES users(id),
    decided_at timestamptz,
    rejection_reason text
);

CREATE TABLE payment_approval_audit (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    approval_id uuid NOT NULL REFERENCES payment_approvals(id) ON DELETE CASCADE,
    action text NOT NULL,
    actor_id uuid REFERENCES users(id),
    notes text,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE remittance_history (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id uuid NOT NULL REFERENCES bulk_payment_jobs(id),
    row_id uuid NOT NULL REFERENCES bulk_payment_job_rows(id),
    status text NOT NULL,
    core_banking_reference text,
    settlement_reference text,
    amount numeric(18, 2) NOT NULL,
    currency text NOT NULL,
    fx_rate numeric(18, 6),
    charges numeric(18, 2),
    error_message text,
    attempted_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz
);

ALTER TABLE bulk_payment_job_rows
    ADD CONSTRAINT fk_rows_remittance FOREIGN KEY (remittance_id) REFERENCES remittance_history(id);

CREATE INDEX idx_jobs_user ON bulk_payment_jobs(user_id);
CREATE INDEX idx_job_rows_job ON bulk_payment_job_rows(job_id);
CREATE INDEX idx_approvals_status ON payment_approvals(status);
CREATE INDEX idx_remittance_job ON remittance_history(job_id);
