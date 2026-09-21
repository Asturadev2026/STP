-- What the AI actually read off the document (as its own fields, not just buried in prose),
-- so the reviewer can compare it side-by-side against the transaction's real beneficiary/amount.
ALTER TABLE bulk_payment_documents
    ADD COLUMN ai_extracted_beneficiary_name text,
    ADD COLUMN ai_extracted_amount text;
