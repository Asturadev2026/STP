-- Identity & security core: users, auth history, sessions, audit trail.
-- Usernames/emails are plain `text`; case-insensitive uniqueness and lookup use
-- lower() functional indexes rather than the `citext` type, since Npgsql/Dapper
-- cannot resolve `citext`'s CLR type without extra type-mapping configuration.
CREATE TABLE users (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    username text NOT NULL,
    email text NOT NULL,
    phone_number text,
    password_hash text NOT NULL,
    role text NOT NULL CHECK (role IN ('ADMIN', 'CUSTOMER', 'RM', 'SUPER_ADMIN', 'PAYMENT_TEAM')),
    customer_segment text,
    core_banking_customer_id text,
    is_locked boolean NOT NULL DEFAULT false,
    failed_attempts int NOT NULL DEFAULT 0,
    locked_at timestamptz,
    is_active boolean NOT NULL DEFAULT true,
    temp_password boolean NOT NULL DEFAULT false,
    first_login boolean NOT NULL DEFAULT true,
    password_changed_at timestamptz,
    password_expires_at timestamptz,
    last_login_at timestamptz,
    last_login_ip inet,
    created_by uuid REFERENCES users(id),
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE password_history (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    password_hash text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE security_questions (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    question text NOT NULL,
    answer_hash text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz
);

CREATE TABLE otp_codes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    code_hash text NOT NULL,
    purpose text NOT NULL CHECK (purpose IN ('LOGIN', 'PASSWORD_RESET')),
    attempts int NOT NULL DEFAULT 0,
    max_attempts int NOT NULL DEFAULT 3,
    consumed_at timestamptz,
    expires_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE sessions (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    token_hash text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    ip_address inet,
    country text,
    city text,
    isp text,
    device_info jsonb,
    created_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    last_activity_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE audit_log (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid REFERENCES users(id),
    action text NOT NULL,
    action_status text NOT NULL,
    details jsonb,
    ip_address inet,
    device_info jsonb,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE transaction_security_log (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid REFERENCES users(id),
    job_id uuid,
    event_type text NOT NULL,
    risk_score numeric,
    scorecard jsonb,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE UNIQUE INDEX idx_users_username_lower ON users(lower(username));
CREATE UNIQUE INDEX idx_users_email_lower ON users(lower(email));
CREATE INDEX idx_otp_codes_user_purpose ON otp_codes(user_id, purpose);
CREATE INDEX idx_sessions_user ON sessions(user_id);
CREATE INDEX idx_audit_log_user ON audit_log(user_id);
