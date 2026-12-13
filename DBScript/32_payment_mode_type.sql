-- =====================================================================
-- 32_payment_mode_type.sql
-- Purpose : Creating a payment mode from Master > Payment modes failed with
--           "null value in column mode_type ... violates not-null constraint": usp_payment_mode_upd
--           (03_procedures.sql) never sets tbl_payment_mode.mode_type, which bill/voucher posting
--           uses to decide cash vs bank/UPI/cheque vs credit.
--           Adds an 8-argument usp_payment_mode_upd that takes p_mode_type. It has NO parameter
--           defaults, so a 7-argument call can only match the old version and an 8-argument call
--           only this one (no "procedure ... is not unique" ambiguity). The app now calls this one.
-- Safe    : CREATE OR REPLACE PROCEDURE only. No DROP / DELETE / TRUNCATE. Re-runnable.
-- Run     : psql -h localhost -U <user> -d <db> -f 32_payment_mode_type.sql
-- =====================================================================
\set ON_ERROR_STOP on

CREATE OR REPLACE PROCEDURE usp_payment_mode_upd(
    INOUT p_id INT,
    p_company_id INT,
    p_user_id INT,
    p_name TEXT,
    p_ledger_id INT,
    p_display_order INT,
    p_is_active BOOLEAN,
    p_mode_type TEXT)
LANGUAGE plpgsql
AS $$
DECLARE
    v_type TEXT := upper(btrim(COALESCE(p_mode_type, '')));
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name) = '' THEN RAISE EXCEPTION 'Payment mode name is required'; END IF;
    IF v_type NOT IN ('CASH','BANK','UPI','CHEQUE','CREDIT') THEN
        RAISE EXCEPTION 'Choose a mode type: Cash, Bank, UPI, Cheque or Credit';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM acc_ledger WHERE ledger_id = p_ledger_id AND company_id = p_company_id) THEN
        RAISE EXCEPTION 'Ledger not found';
    END IF;
    IF EXISTS (SELECT 1 FROM tbl_payment_mode
                WHERE company_id = p_company_id AND lower(btrim(mode_name)) = lower(btrim(p_name))
                  AND mode_id IS DISTINCT FROM p_id) THEN
        RAISE EXCEPTION 'A payment mode with this name already exists';
    END IF;
    IF p_id IS NULL THEN
        INSERT INTO tbl_payment_mode(company_id, mode_name, mode_type, linked_ledger_id, is_active, display_order)
        VALUES (p_company_id, btrim(p_name), v_type, p_ledger_id, COALESCE(p_is_active, TRUE),
                GREATEST(COALESCE(p_display_order, 0), 0))
        RETURNING mode_id INTO p_id;
    ELSE
        UPDATE tbl_payment_mode
           SET mode_name = btrim(p_name), mode_type = v_type, linked_ledger_id = p_ledger_id,
               is_active = COALESCE(p_is_active, TRUE), display_order = GREATEST(COALESCE(p_display_order, 0), 0)
         WHERE mode_id = p_id AND company_id = p_company_id
        RETURNING mode_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Payment mode not found'; END IF;
    END IF;
END $$;

\echo '>>> 32 applied: usp_payment_mode_upd(..., p_mode_type) available'
