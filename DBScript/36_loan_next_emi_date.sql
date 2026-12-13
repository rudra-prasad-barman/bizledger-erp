-- =====================================================================
-- 36_loan_next_emi_date.sql
-- Purpose : After an EMI was posted, usp_loan_emi_post set
--               next_emi_date = start_date + (installments paid) months
--           which is the due date of the installment JUST paid, not of the next one (QA: loan
--           started 04-12-2026, first EMI due 04-01-2027; after paying EMI 1 the "Next due" still
--           showed 04-01-2027). The next due date now moves one month on from the current next due
--           date (the date the user entered on the loan), or from start_date + installments paid
--           when no next due date was set. Closing a loan (all installments paid or nothing
--           outstanding) still clears the date.
--           Both usp_loan_emi_post overloads hold this statement; both are patched in place
--           (pg_get_functiondef, text replace, CREATE OR REPLACE - same signature and owner).
-- Safe    : CREATE OR REPLACE PROCEDURE only. No DELETE / DROP / TRUNCATE. No data is changed
--           (live had no loans on 2026-12-06). Re-runnable: an already patched procedure is skipped.
-- Run     : psql, after 35.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 36_loan_next_emi_date.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 36_loan_next_emi_date.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: re-run usp_loan_emi_post from 03_procedures.sql.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

DO $$
DECLARE
    r RECORD;
    v_def TEXT;
    v_old CONSTANT TEXT := 'ELSE (start_date + make_interval(months => v_inst))::DATE END';
    v_new CONSTANT TEXT := 'ELSE (COALESCE(next_emi_date, (start_date + make_interval(months => v_inst))::DATE) + INTERVAL ''1 month'')::DATE END';
BEGIN
    FOR r IN
        SELECT p.oid, p.pronargs
          FROM pg_proc p
          JOIN pg_namespace n ON n.oid = p.pronamespace
         WHERE n.nspname = 'public' AND p.proname = 'usp_loan_emi_post'
         ORDER BY p.pronargs
    LOOP
        v_def := replace(pg_get_functiondef(r.oid), chr(13), '');
        IF position(v_new IN v_def) > 0 THEN
            RAISE NOTICE 'usp_loan_emi_post/% args: already patched - skipped', r.pronargs;
        ELSIF position(v_old IN v_def) = 0 THEN
            RAISE NOTICE 'usp_loan_emi_post/% args: next-due statement not found - nothing to patch', r.pronargs;
        ELSE
            EXECUTE replace(v_def, v_old, v_new);
            RAISE NOTICE 'usp_loan_emi_post/% args: next due date now advances one month per EMI', r.pronargs;
        END IF;
    END LOOP;
END
$$;

SELECT p.pronargs AS args,
       position('COALESCE(next_emi_date, (start_date + make_interval(months => v_inst))::DATE)' IN p.prosrc) > 0 AS patched
  FROM pg_proc p
 WHERE p.proname = 'usp_loan_emi_post'
 ORDER BY p.pronargs;

\if :do_commit
COMMIT;
\echo '36: COMMITTED'
\else
ROLLBACK;
\echo '36: DRY RUN - rolled back. Re-run with -v do_commit=true to save.'
\endif
