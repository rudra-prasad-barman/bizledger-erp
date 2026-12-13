-- Step 9: simple meanings on screen setting.
-- Date: 2026-12-05
-- Rollback note: restore from the Step 1 backup if needed; no destructive rollback is defined.

BEGIN;

ALTER TABLE tbl_company_profile
    ADD COLUMN IF NOT EXISTS show_simple_meanings BOOLEAN NOT NULL DEFAULT TRUE;

UPDATE tbl_company_profile
   SET show_simple_meanings=COALESCE(show_simple_meanings,TRUE);

COMMIT;
