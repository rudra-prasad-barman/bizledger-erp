-- Company setup and report pages read this optional QR image path.
BEGIN;

ALTER TABLE tbl_company_profile
    ADD COLUMN IF NOT EXISTS company_qr_path TEXT;

COMMIT;
