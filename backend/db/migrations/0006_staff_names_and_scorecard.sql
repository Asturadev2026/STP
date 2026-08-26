-- Support for staff "Employee Name" (distinct from username/Employee ID) and a
-- richer per-login security scorecard, both surfaced in the Admin/RM/SuperAdmin UIs.
ALTER TABLE users ADD COLUMN full_name text;

INSERT INTO system_config (key, value, description)
VALUES ('temp_password_expiry_hours', '24', 'Hours before a temporary password expires (not yet enforced)')
ON CONFLICT (key) DO NOTHING;
