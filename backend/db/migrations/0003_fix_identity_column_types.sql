-- Fix-forward: the initial 0001 migration used `citext` for username/email,
-- which Npgsql/Dapper cannot resolve to a CLR type without extra type-mapping
-- configuration ("Reading as 'System.Object' is not supported..."). Convert
-- to plain `text` with case-insensitive uniqueness enforced via functional
-- indexes on lower(...) instead.
ALTER TABLE users DROP CONSTRAINT IF EXISTS users_username_key;
ALTER TABLE users DROP CONSTRAINT IF EXISTS users_email_key;
ALTER TABLE users ALTER COLUMN username TYPE text;
ALTER TABLE users ALTER COLUMN email TYPE text;

CREATE UNIQUE INDEX IF NOT EXISTS idx_users_username_lower ON users(lower(username));
CREATE UNIQUE INDEX IF NOT EXISTS idx_users_email_lower ON users(lower(email));

DROP EXTENSION IF EXISTS citext;
