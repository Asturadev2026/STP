-- The amount actually reserved against the remitter account at submission time, in the
-- remitter account's own currency (not the row's beneficiary currency). Needed so a later
-- release (reject/expiry/row failure) always returns exactly what was held, rather than
-- re-converting the row's raw beneficiary-currency amount at a possibly-drifted FX rate.
ALTER TABLE bulk_payment_job_rows ADD COLUMN held_amount numeric(18, 2);
