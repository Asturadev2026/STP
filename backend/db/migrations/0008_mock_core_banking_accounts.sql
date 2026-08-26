-- Persists MockCoreBankingProvider's demo account balances so they survive a backend restart.
-- Specific to the mock implementation of ICoreBankingProvider — a real bank's adapter would
-- call that bank's own core-banking system instead and would have no use for this table.
CREATE TABLE mock_core_banking_accounts (
    account_id text PRIMARY KEY,
    customer_id text NOT NULL,
    iban text,
    name text NOT NULL,
    currency text NOT NULL,
    branch_id text NOT NULL,
    branch_name text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    is_frozen boolean NOT NULL DEFAULT false,
    available_balance numeric(18, 2) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX idx_mock_core_banking_accounts_customer_id ON mock_core_banking_accounts(customer_id);
