-- AI-assisted verification of a bulk payment supporting document against the transaction it
-- was uploaded for. Advisory only — never gates approve/reject, an RM still makes the call.
ALTER TABLE bulk_payment_documents
    ADD COLUMN ai_verification_status text NOT NULL DEFAULT 'PENDING'
        CHECK (ai_verification_status IN ('PENDING', 'COMPLETE', 'FAILED', 'SKIPPED')),
    ADD COLUMN ai_match_score integer,
    ADD COLUMN ai_match_reasoning text,
    ADD COLUMN ai_fabrication_note text,
    ADD COLUMN ai_verified_at timestamptz;
