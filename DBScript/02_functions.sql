-- Core helper and report functions
-- =====================================================================
-- BizLedger ERP - FUNCTIONS
-- File order: 2 of 4 (table.txt, fn.txt, sp.txt, data.txt)
-- Run after table.txt. Functions reference tables only, so this file
-- can run before sp.txt.
-- =====================================================================


-- ---------------------------------------------------------------------
-- PART 1 : UTILITY FUNCTIONS
-- ---------------------------------------------------------------------

CREATE OR REPLACE FUNCTION fn_get_round2(p NUMERIC) RETURNS NUMERIC
LANGUAGE sql IMMUTABLE AS $$ SELECT round(COALESCE(p, 0), 2) $$;

CREATE OR REPLACE FUNCTION fn_get_fy_id(p_company INT, p_date DATE) RETURNS INT
LANGUAGE plpgsql STABLE AS $$
DECLARE v_fy INT; v_closed BOOLEAN;
BEGIN
    SELECT fy_id, is_closed INTO v_fy, v_closed
      FROM acc_financial_year
     WHERE company_id = p_company AND p_date BETWEEN start_date AND end_date;
    IF v_fy IS NULL THEN
        RAISE EXCEPTION 'No financial year defined for date % (company %)', p_date, p_company;
    END IF;
    IF v_closed THEN
        RAISE EXCEPTION 'Financial year is closed for date %', p_date;
    END IF;
    RETURN v_fy;
END $$;

CREATE OR REPLACE FUNCTION fn_get_system_ledger(p_company INT, p_code TEXT) RETURNS INT
LANGUAGE plpgsql STABLE AS $$
DECLARE v_id INT;
BEGIN
    SELECT ledger_id INTO v_id FROM acc_ledger
     WHERE company_id = p_company AND ledger_code = p_code;
    IF v_id IS NULL THEN
        RAISE EXCEPTION 'System ledger % missing for company % - run usp_company_setup', p_code, p_company;
    END IF;
    RETURN v_id;
END $$;

CREATE OR REPLACE FUNCTION fn_get_next_voucher_no(p_company INT, p_fy INT, p_type TEXT) RETURNS TEXT
LANGUAGE plpgsql AS $$
DECLARE v_prefix TEXT; v_no INT; v_pad INT; v_label TEXT;
BEGIN
    UPDATE tbl_code_sequence SET last_no = last_no + 1
     WHERE company_id = p_company AND fy_id = p_fy AND voucher_type = p_type
    RETURNING prefix, last_no, pad_length INTO v_prefix, v_no, v_pad;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'No voucher series for type % in FY %', p_type, p_fy;
    END IF;
    SELECT fy_label INTO v_label FROM acc_financial_year WHERE fy_id = p_fy;
    RETURN v_prefix || lpad(v_no::TEXT, v_pad, '0') || '/' || v_label;
END $$;

CREATE OR REPLACE FUNCTION fn_get_next_code(p_company INT, p_fy INT, p_entity_code TEXT)
RETURNS TEXT
LANGUAGE plpgsql AS $$
DECLARE
    v_prefix TEXT;
    v_no INT;
    v_pad INT;
BEGIN
    IF p_entity_code IS NULL OR p_entity_code NOT IN ('PTR','DST','VND','EMP','STK') THEN
        RAISE EXCEPTION 'Invalid code entity %', p_entity_code;
    END IF;

    UPDATE tbl_code_sequence
       SET last_no = last_no + 1
     WHERE company_id = p_company
       AND fy_id = p_fy
       AND entity_code = p_entity_code
    RETURNING prefix, last_no, pad_length
         INTO v_prefix, v_no, v_pad;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'No code sequence for entity % in FY %', p_entity_code, p_fy;
    END IF;
    RETURN v_prefix || lpad(v_no::TEXT, v_pad, '0');
END $$;

CREATE OR REPLACE FUNCTION fn_get_words_hundreds(p_n INT) RETURNS TEXT
LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    ones TEXT[] := ARRAY['','One','Two','Three','Four','Five','Six','Seven','Eight','Nine','Ten',
                         'Eleven','Twelve','Thirteen','Fourteen','Fifteen','Sixteen','Seventeen','Eighteen','Nineteen'];
    tens TEXT[] := ARRAY['','','Twenty','Thirty','Forty','Fifty','Sixty','Seventy','Eighty','Ninety'];
    n INT := p_n;
    r TEXT := '';
BEGIN
    IF n >= 100 THEN
        r := ones[n / 100 + 1] || ' Hundred';
        n := n % 100;
        IF n > 0 THEN r := r || ' '; END IF;
    END IF;
    IF n >= 20 THEN
        r := r || tens[n / 10 + 1];
        IF n % 10 > 0 THEN r := r || ' ' || ones[n % 10 + 1]; END IF;
    ELSIF n > 0 THEN
        r := r || ones[n + 1];
    END IF;
    RETURN r;
END $$;

-- Indian numbering: Crore, Lakh, Thousand, Hundred
CREATE OR REPLACE FUNCTION fn_get_amount_words(p_amount NUMERIC) RETURNS TEXT
LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    v_abs    NUMERIC := abs(fn_get_round2(p_amount));
    v_rupees BIGINT  := floor(v_abs);
    v_paise  INT     := round((v_abs - floor(v_abs)) * 100);
    v_parts  TEXT[]  := '{}';
    v_words  TEXT;
BEGIN
    IF v_rupees >= 10000000 THEN
        v_parts := v_parts || (fn_get_words_hundreds((v_rupees / 10000000)::INT) || ' Crore');
    END IF;
    IF (v_rupees / 100000) % 100 > 0 THEN
        v_parts := v_parts || (fn_get_words_hundreds(((v_rupees / 100000) % 100)::INT) || ' Lakh');
    END IF;
    IF (v_rupees / 1000) % 100 > 0 THEN
        v_parts := v_parts || (fn_get_words_hundreds(((v_rupees / 1000) % 100)::INT) || ' Thousand');
    END IF;
    IF v_rupees % 1000 > 0 THEN
        v_parts := v_parts || fn_get_words_hundreds((v_rupees % 1000)::INT);
    END IF;
    v_words := 'INR ' || CASE WHEN v_rupees = 0 THEN 'Zero' ELSE array_to_string(v_parts, ' ') END;
    IF v_paise > 0 THEN
        v_words := v_words || ' and ' || fn_get_words_hundreds(v_paise) || ' Paise';
    END IF;
    RETURN v_words || ' Only';
END $$;

CREATE OR REPLACE FUNCTION fn_get_user_right(p_company INT, p_user INT, p_menu INT, p_action TEXT) RETURNS BOOLEAN
LANGUAGE sql STABLE AS $$
    WITH access_context AS (
        SELECT u.user_role, m.menu_upper_code, m.islock,
               parent.menu_id IS NOT NULL AND NOT parent.islock AS parent_unlocked,
               mp.can_view AS direct_can_view,
               ua.can_add AS direct_can_add,
               ua.can_update AS direct_can_update,
               ua.can_delete AS direct_can_delete,
               ua.can_export AS direct_can_export,
               ua.can_approve AS direct_can_approve,
               tp.can_view AS type_can_view,
               tp.can_add AS type_can_add,
               tp.can_update AS type_can_update,
               tp.can_delete AS type_can_delete,
               tp.can_export AS type_can_export,
               tp.can_approve AS type_can_approve
          FROM tbl_manu m
          JOIN tbl_user_master u
            ON u.company_id = p_company AND u.user_id = p_user
           AND u.is_active AND NOT u.islock
          LEFT JOIN tbl_manu parent
            ON parent.manu_code = m.menu_upper_code
           AND parent.menu_upper_code = 0
          LEFT JOIN tbl_menupermission mp
            ON mp.company_id = u.company_id AND mp.user_id = u.user_id
           AND mp.menu_id = m.menu_id
          LEFT JOIN tbl_user_accesstype_master ua
            ON ua.company_id = u.company_id AND ua.user_id = u.user_id
           AND ua.menu_id = m.menu_id
          LEFT JOIN tbl_user_type_menupermission tp
            ON tp.company_id = u.company_id AND tp.user_type_id = u.user_type_id
           AND tp.menu_id = m.menu_id
         WHERE m.menu_id = p_menu
    )
    SELECT COALESCE((
        SELECT CASE
                 WHEN islock OR (menu_upper_code <> 0 AND NOT parent_unlocked) THEN FALSE
                 WHEN upper(btrim(user_role)) = 'ADMIN' THEN TRUE
                 WHEN upper(COALESCE(p_action, '')) = 'VIEW'
                   THEN COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE)
                 WHEN upper(COALESCE(p_action, '')) = 'ADD'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_add, FALSE) OR COALESCE(type_can_add, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'UPDATE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_update, FALSE) OR COALESCE(type_can_update, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'DELETE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_delete, FALSE) OR COALESCE(type_can_delete, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'EXPORT'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_export, FALSE) OR COALESCE(type_can_export, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'APPROVE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_approve, FALSE) OR COALESCE(type_can_approve, FALSE))
                 ELSE FALSE
               END
          FROM access_context
    ), FALSE)
$$;

CREATE OR REPLACE FUNCTION fn_branch_bcode_before_insert() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_next_code BIGINT;
BEGIN
    PERFORM pg_advisory_xact_lock(3981, NEW.company_id);
    SELECT COALESCE(MAX(
               CASE WHEN bcode ~ '^[0-9]+$' THEN bcode::BIGINT END), 0) + 1
      INTO v_next_code
      FROM tbl_branch_master
     WHERE company_id = NEW.company_id;

    NEW.bcode := LPAD(v_next_code::TEXT, GREATEST(3, LENGTH(v_next_code::TEXT)), '0');
    RETURN NEW;
END $$;

DROP TRIGGER IF EXISTS trg_branch_bcode_before_insert ON tbl_branch_master;
CREATE TRIGGER trg_branch_bcode_before_insert
    BEFORE INSERT ON tbl_branch_master
    FOR EACH ROW EXECUTE FUNCTION fn_branch_bcode_before_insert();

CREATE OR REPLACE FUNCTION fn_resolve_user_bcode(
    p_company INT, p_user INT, p_requested_bcode TEXT DEFAULT NULL)
RETURNS TEXT LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_role TEXT;
    v_branch_id INT;
    v_user_bcode TEXT;
    v_result TEXT;
BEGIN
    SELECT upper(btrim(u.user_role)), u.branch_id
      INTO v_role, v_branch_id
      FROM tbl_user_master u
     WHERE u.company_id = p_company AND u.user_id = p_user
       AND u.is_active AND NOT u.islock;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user, p_company;
    END IF;

    IF v_branch_id IS NOT NULL THEN
        SELECT b.bcode INTO v_user_bcode
          FROM tbl_branch_master b
         WHERE b.company_id = p_company AND b.branch_id = v_branch_id AND b.is_active;
    END IF;

    IF v_role IN ('ADMIN', 'HEAD OFFICE') THEN
        v_result := NULLIF(btrim(p_requested_bcode), '');
        IF v_result IS NULL THEN
            v_result := v_user_bcode;
        END IF;
        IF v_result IS NULL THEN
            SELECT b.bcode INTO v_result
              FROM tbl_branch_master b
             WHERE b.company_id = p_company AND b.is_active
             ORDER BY b.branch_id
             LIMIT 1;
        END IF;
    ELSE
        v_result := v_user_bcode;
    END IF;

    IF v_result IS NULL OR NOT EXISTS (
        SELECT 1 FROM tbl_branch_master b
         WHERE b.company_id = p_company AND b.bcode = v_result AND b.is_active
    ) THEN
        RAISE EXCEPTION 'No active branch is available for user % in company %', p_user, p_company;
    END IF;
    RETURN v_result;
END $$;

CREATE OR REPLACE FUNCTION fn_get_stock_on(
    p_company INT, p_item INT, p_as_on DATE, p_bcode TEXT)
RETURNS NUMERIC LANGUAGE sql STABLE AS $$
    SELECT COALESCE(SUM(qty), 0)
      FROM tbl_stock_tran
     WHERE company_id = p_company AND item_id = p_item AND tran_date <= p_as_on
       AND (p_bcode IS NULL OR bcode = p_bcode)
$$;

CREATE OR REPLACE FUNCTION fn_get_stock_on(p_company INT, p_item INT, p_as_on DATE)
RETURNS NUMERIC LANGUAGE sql STABLE AS $$
    SELECT fn_get_stock_on(
        p_company, p_item, p_as_on,
        fn_resolve_user_bcode(
            p_company,
            NULLIF(current_setting('app.user_id', TRUE), '')::INT,
            NULLIF(btrim(current_setting('app.branch_bcode', TRUE)), '')))
$$;

CREATE OR REPLACE FUNCTION fn_branch_bcode_guard() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_user_id INT;
    v_role TEXT;
    v_user_bcode TEXT;
    v_requested_bcode TEXT;
BEGIN
    v_user_id := NULLIF(current_setting('app.user_id', TRUE), '')::INT;
    IF v_user_id IS NULL THEN
        RAISE EXCEPTION 'Branch context is required when writing %', TG_TABLE_NAME;
    END IF;
    v_requested_bcode := NULLIF(btrim(current_setting('app.branch_bcode', TRUE)), '');

    IF TG_OP IN ('UPDATE', 'DELETE') THEN
        SELECT upper(btrim(u.user_role)),
               b.bcode
          INTO v_role, v_user_bcode
          FROM tbl_user_master u
          LEFT JOIN tbl_branch_master b
            ON b.company_id = u.company_id AND b.branch_id = u.branch_id AND b.is_active
         WHERE u.company_id = OLD.company_id AND u.user_id = v_user_id
           AND u.is_active AND NOT u.islock;
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Active user % does not belong to company %', v_user_id, OLD.company_id;
        END IF;
        IF v_role NOT IN ('ADMIN', 'HEAD OFFICE') AND OLD.bcode IS DISTINCT FROM v_user_bcode THEN
            RAISE EXCEPTION 'User % cannot modify branch % records', v_user_id, OLD.bcode;
        END IF;
        IF v_role IN ('ADMIN', 'HEAD OFFICE')
           AND v_requested_bcode IS NOT NULL
           AND OLD.bcode IS DISTINCT FROM v_requested_bcode THEN
            RAISE EXCEPTION 'Selected branch does not match the record branch';
        END IF;
        IF TG_OP = 'DELETE' THEN
            RETURN OLD;
        END IF;
        NEW.bcode := OLD.bcode;
        RETURN NEW;
    END IF;

    NEW.bcode := fn_resolve_user_bcode(NEW.company_id, v_user_id, v_requested_bcode);
    RETURN NEW;
END $$;

DO $$
DECLARE r RECORD;
BEGIN
    FOR r IN SELECT unnest(ARRAY[
        'acc_ledger', 'acc_company_bank', 'tbl_voucher_master', 'tbl_stock_entry',
        'tbl_stock_tran', 'tbl_company_jar_stock', 'tbl_partner_investment',
        'tbl_employee_salary', 'tbl_attendance_punch', 'tbl_attendance_daily',
        'tbl_salary_slip', 'tbl_salary_payment', 'wacc_tran',
        'tbl_vehicle_trip', 'tbl_vehicle_expense', 'tbl_emipartpayment_master',
        'tbl_bank_reconciliation'
    ]) AS table_name LOOP
        IF to_regclass(format('public.%I', r.table_name)) IS NOT NULL THEN
            EXECUTE format('DROP TRIGGER IF EXISTS trg_branch_bcode_guard ON %I', r.table_name);
            EXECUTE format(
                'CREATE TRIGGER trg_branch_bcode_guard BEFORE INSERT OR UPDATE OR DELETE ON %I
                 FOR EACH ROW EXECUTE FUNCTION fn_branch_bcode_guard()', r.table_name);
        ELSE
            RAISE NOTICE 'Skipping branch guard trigger for missing table %', r.table_name;
        END IF;
    END LOOP;
END $$;


-- ---------------------------------------------------------------------
-- PART 2 : AUDIT TRIGGER FUNCTION AND ATTACHMENT
-- ---------------------------------------------------------------------

CREATE OR REPLACE FUNCTION fn_trg_audit_log() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_key  TEXT := TG_ARGV[0];
    v_user INT  := NULLIF(current_setting('app.user_id', true), '')::INT;
    v_old  JSONB;
    v_new  JSONB;
    v_src  JSONB;
BEGIN
    IF TG_OP = 'INSERT' THEN
        v_new := to_jsonb(NEW);
    ELSIF TG_OP = 'UPDATE' THEN
        v_old := to_jsonb(OLD);
        v_new := to_jsonb(NEW);
    ELSE
        v_old := to_jsonb(OLD);
    END IF;
    v_src := COALESCE(v_new, v_old);

    INSERT INTO tbl_audit_log (company_id, table_name, record_id, operation_type,
                               old_data, new_data, user_id, ip_address)
    VALUES ((v_src->>'company_id')::INT, TG_TABLE_NAME, v_src->>v_key, TG_OP,
            v_old, v_new, v_user, inet_client_addr());

    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    RETURN NEW;
END $$;

-- Attach the audit trigger to every business table.
-- pass_master is intentionally excluded so password hashes are never logged.
DO $$
DECLARE r RECORD;
BEGIN
    FOR r IN SELECT * FROM (VALUES
        ('tbl_company_profile','company_id'), ('tbl_company_details','details_id'),
        ('acc_financial_year','fy_id'), ('tbl_code_sequence','series_id'),
        ('acc_account_group','group_id'), ('acc_ledger','ledger_id'),
        ('acc_cost_center','cost_center_id'), ('acc_tax_rate_master','tax_rate_id'),
        ('acc_company_bank','account_id'), ('tbl_payment_mode','mode_id'),
        ('tbl_vendor_master','vendor_id'), ('tbl_vendor_details','details_id'),
        ('tbl_customer_master','customer_id'), ('tbl_customer_details','details_id'),
        ('tbl_item_master','item_id'), ('tbl_vehicle_master','vehicle_id'),
        ('tbl_loanmaster','loan_id'), ('tbl_user_master','user_id'),
        ('tbl_user_accesstype_master','access_id'), ('tbl_menupermission','permission_id'),
        ('tbl_voucher_master','voucher_id'), ('tbl_voucher_item_details','line_id'),
        ('tbl_bill_dispatch_eway','dispatch_id'), ('tbl_stock_tran','stock_tran_id'),
        ('wacc_tran','tran_id'), ('tbl_vehicle_trip','trip_id'),
        ('tbl_vehicle_expense','expense_id'), ('tbl_emipartpayment_master','emi_payment_id'),
        ('tbl_bank_reconciliation','recon_id'),
        ('tbl_branch_master','branch_id'), ('tbl_user_type_master','user_type_id'),
        ('tbl_user_type_menupermission','permission_id'),
        ('tbl_designation_master','designation_id'), ('tbl_item_category','category_id'),
        ('tbl_item_subcategory','subcategory_id'),
        ('tbl_product_raw_material_map','map_id'), ('tbl_company_jar_stock','jar_stock_id'),
        ('tbl_partner_master','partner_id'), ('tbl_partner_investment','investment_id'),
        ('tbl_stock_entry','stock_entry_id'), ('tbl_stock_entry_line','line_id'),
        ('tbl_department_master','department_id'), ('tbl_employee_master','employee_id'),
        ('tbl_employee_salary','salary_id'), ('tbl_attendance_punch','punch_id'),
        ('tbl_attendance_daily','attendance_id'), ('tbl_salary_slip','slip_id'),
        ('tbl_salary_payment','payment_id')
    ) AS t(tbl, pk) LOOP
        IF to_regclass(format('public.%I', r.tbl)) IS NOT NULL THEN
            EXECUTE format('DROP TRIGGER IF EXISTS trg_audit ON %I', r.tbl);
            EXECUTE format('CREATE TRIGGER trg_audit AFTER INSERT OR UPDATE OR DELETE ON %I
                            FOR EACH ROW EXECUTE FUNCTION fn_trg_audit_log(%L)', r.tbl, r.pk);
        ELSE
            RAISE NOTICE 'Skipping audit trigger for missing table %', r.tbl;
        END IF;
    END LOOP;
END $$;


-- ---------------------------------------------------------------------
-- PART 3 : DOUBLE-ENTRY POSTING ENGINE
-- ---------------------------------------------------------------------

-- Single entry point for every accounting line.
CREATE OR REPLACE FUNCTION fn_post_line(
    p_company     INT,
    p_voucher     BIGINT,
    p_date        DATE,
    p_ledger      INT,
    p_drcr        TEXT,
    p_amount      NUMERIC,
    p_category    TEXT,
    p_cost_center INT,
    p_vehicle     INT,
    p_ref_type    TEXT,
    p_narration   TEXT DEFAULT NULL)
RETURNS VOID LANGUAGE plpgsql AS $$
DECLARE v_group INT; v_line INT; v_bcode TEXT;
BEGIN
    IF p_amount IS NULL OR p_amount = 0 THEN RETURN; END IF;
    IF p_amount < 0 THEN
        RAISE EXCEPTION 'Posting amount must be positive (got %). Post on the opposite side.', p_amount;
    END IF;
    IF p_drcr NOT IN ('Dr','Cr') THEN
        RAISE EXCEPTION 'Invalid Dr/Cr flag %', p_drcr;
    END IF;

    SELECT group_id INTO v_group FROM acc_ledger
     WHERE ledger_id = p_ledger AND company_id = p_company;
    IF v_group IS NULL THEN
        RAISE EXCEPTION 'Ledger % does not belong to company %', p_ledger, p_company;
    END IF;
    SELECT bcode INTO v_bcode
      FROM tbl_voucher_master
     WHERE voucher_id = p_voucher AND company_id = p_company;
    IF v_bcode IS NULL THEN
        RAISE EXCEPTION 'Voucher % does not belong to company %', p_voucher, p_company;
    END IF;

    SELECT COALESCE(MAX(tran_line_no), 0) + 1 INTO v_line
      FROM wacc_tran WHERE voucher_id = p_voucher;

    INSERT INTO wacc_tran (company_id, bcode, voucher_id, tran_line_no, tran_date, ledger_id, ledger_group_id,
                           dr_cr, amount, category_tag, cost_center_id, vehicle_id,
                           reference_type, reference_id, narration)
    VALUES (p_company, v_bcode, p_voucher, v_line, p_date, p_ledger, v_group,
            p_drcr, p_amount, p_category, p_cost_center, p_vehicle,
            p_ref_type, p_voucher, p_narration);
END $$;

CREATE OR REPLACE FUNCTION fn_check_voucher_balance(p_voucher BIGINT) RETURNS VOID
LANGUAGE plpgsql AS $$
DECLARE v_diff NUMERIC;
BEGIN
    SELECT COALESCE(SUM(CASE WHEN dr_cr = 'Dr' THEN amount ELSE -amount END), 0)
      INTO v_diff FROM wacc_tran WHERE voucher_id = p_voucher;
    IF v_diff <> 0 THEN
        RAISE EXCEPTION 'Voucher % is not balanced (Dr minus Cr = %)', p_voucher, v_diff;
    END IF;
END $$;

-- Database-level guarantee: any commit that leaves an unbalanced voucher fails.
CREATE OR REPLACE FUNCTION fn_trg_check_balance() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        PERFORM fn_check_voucher_balance(OLD.voucher_id);
    ELSE
        PERFORM fn_check_voucher_balance(NEW.voucher_id);
    END IF;
    RETURN NULL;
END $$;

DROP TRIGGER IF EXISTS trg_wacc_balance_guard ON wacc_tran;
CREATE CONSTRAINT TRIGGER trg_wacc_balance_guard
    AFTER INSERT OR UPDATE OR DELETE ON wacc_tran
    DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW EXECUTE FUNCTION fn_trg_check_balance();

-- Common finishing step for every voucher: store totals, words, status.
CREATE OR REPLACE FUNCTION fn_post_finish(
    p_voucher BIGINT, p_taxable NUMERIC, p_cgst NUMERIC, p_sgst NUMERIC,
    p_igst NUMERIC, p_round_off NUMERIC, p_total NUMERIC, p_eway BOOLEAN)
RETURNS VOID LANGUAGE plpgsql AS $$
BEGIN
    PERFORM fn_check_voucher_balance(p_voucher);
    UPDATE tbl_voucher_master
       SET taxable_amount       = p_taxable,
           cgst_amount          = p_cgst,
           sgst_amount          = p_sgst,
           igst_amount          = p_igst,
           round_off_amount     = p_round_off,
           transaction_amount   = p_total,
           paid_amount          = CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN 0
               ELSE p_total
           END,
           balance_due          = CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN p_total
               ELSE 0
           END,
           payment_status       = CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN')
                   THEN CASE WHEN p_total=0 THEN 'PAID' ELSE 'UNPAID' END
               ELSE 'PAID'
           END,
           amount_in_words      = fn_get_amount_words(p_total),
           eway_bill_required   = p_eway,
           voucher_status       = 'POSTED'
     WHERE voucher_id = p_voucher;
END $$;


-- ---------------------------------------------------------------------
-- PART 4 : ACCOUNTING REPORTS
-- ---------------------------------------------------------------------

CREATE OR REPLACE FUNCTION fn_rpt_day_book(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (db_date DATE, db_voucher_no TEXT, db_voucher_type TEXT, db_ledger TEXT,
               db_dr_cr TEXT, db_amount NUMERIC, db_category TEXT, db_narration TEXT)
LANGUAGE sql STABLE AS $$
    SELECT w.tran_date, v.voucher_no::TEXT, v.voucher_type::TEXT, l.ledger_name::TEXT,
           w.dr_cr::TEXT, w.amount, w.category_tag::TEXT, COALESCE(w.narration, v.narration)::TEXT
      FROM wacc_tran w
      JOIN tbl_voucher_master v ON v.voucher_id = w.voucher_id
      JOIN acc_ledger l ON l.ledger_id = w.ledger_id
     WHERE w.company_id = p_company AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode = p_bcode)
     ORDER BY w.tran_date, v.voucher_id, w.tran_line_no
$$;

CREATE OR REPLACE FUNCTION fn_rpt_ledger(
    p_company INT, p_ledger INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (stmt_date DATE, stmt_voucher_no TEXT, stmt_voucher_type TEXT, stmt_particulars TEXT,
               stmt_debit NUMERIC, stmt_credit NUMERIC, stmt_balance NUMERIC)
LANGUAGE plpgsql STABLE AS $$
DECLARE v_open NUMERIC;
BEGIN
    SELECT CASE WHEN p_bcode IS NULL OR al.bcode = p_bcode
                THEN CASE WHEN al.opening_balance_type = 'Dr' THEN al.opening_balance ELSE -al.opening_balance END
                ELSE 0 END
      INTO v_open FROM acc_ledger al WHERE al.ledger_id = p_ledger AND al.company_id = p_company;
    IF NOT FOUND THEN RAISE EXCEPTION 'Ledger % not found', p_ledger; END IF;

    v_open := v_open + COALESCE((
        SELECT SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END)
          FROM wacc_tran w
         WHERE w.company_id = p_company AND w.ledger_id = p_ledger AND w.tran_date < p_from
           AND (p_bcode IS NULL OR w.bcode = p_bcode)), 0);

    RETURN QUERY SELECT p_from, NULL::TEXT, NULL::TEXT, 'Opening Balance'::TEXT,
                        NULL::NUMERIC, NULL::NUMERIC, v_open;

    RETURN QUERY
        SELECT s.tdate, s.vno, s.vtype, s.part, s.dr, s.cr,
               v_open + SUM(s.signed) OVER (ORDER BY s.tdate, s.tid)
          FROM (
            SELECT w.tran_date AS tdate, w.tran_id AS tid,
                   v.voucher_no::TEXT AS vno, v.voucher_type::TEXT AS vtype,
                   COALESCE((SELECT string_agg(DISTINCT l2.ledger_name, ', ')
                               FROM wacc_tran w2
                               JOIN acc_ledger l2 ON l2.ledger_id = w2.ledger_id
                              WHERE w2.voucher_id = w.voucher_id AND w2.ledger_id <> p_ledger
                                AND w2.bcode = w.bcode),
                             w.narration)::TEXT AS part,
                   CASE WHEN w.dr_cr = 'Dr' THEN w.amount END AS dr,
                   CASE WHEN w.dr_cr = 'Cr' THEN w.amount END AS cr,
                   CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END AS signed
              FROM wacc_tran w
              JOIN tbl_voucher_master v ON v.voucher_id = w.voucher_id
             WHERE w.company_id = p_company AND w.ledger_id = p_ledger
               AND w.tran_date BETWEEN p_from AND p_to
               AND (p_bcode IS NULL OR w.bcode = p_bcode)
          ) s
         ORDER BY s.tdate, s.tid;
END $$;

CREATE OR REPLACE FUNCTION fn_rpt_trial_balance(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (tb_ledger_id INT, tb_ledger TEXT, tb_group TEXT, tb_nature TEXT,
               tb_open_dr NUMERIC, tb_open_cr NUMERIC, tb_period_dr NUMERIC, tb_period_cr NUMERIC,
               tb_close_dr NUMERIC, tb_close_cr NUMERIC)
LANGUAGE sql STABLE AS $$
    WITH branches AS (
        SELECT b.bcode, b.branch_name
          FROM tbl_branch_master b
         WHERE b.company_id = p_company AND b.is_active
           AND (p_bcode IS NULL OR b.bcode = p_bcode)
    ),
    branch_count AS (
        SELECT count(*) AS total FROM branches
    ),
    base AS (
        SELECT branch.bcode AS branch_code, branch.branch_name,
               al.ledger_id AS lid, al.ledger_name::TEXT AS lname,
               ag.group_name::TEXT AS gname, ag.nature::TEXT AS nat,
               CASE WHEN al.bcode = branch.bcode
                    THEN CASE WHEN al.opening_balance_type = 'Dr'
                              THEN al.opening_balance ELSE -al.opening_balance END
                    ELSE 0 END AS open_net
          FROM branches branch
          JOIN acc_ledger al
            ON al.company_id = p_company AND al.is_active
          JOIN acc_account_group ag ON ag.group_id = al.group_id
         WHERE al.bcode = branch.bcode OR EXISTS (
               SELECT 1 FROM wacc_tran branch_w
                WHERE branch_w.company_id = p_company
                  AND branch_w.ledger_id = al.ledger_id
                  AND branch_w.bcode = branch.bcode
                  AND branch_w.tran_date <= p_to
          )
    ),
    mv AS (
        SELECT w.bcode AS branch_code, w.ledger_id AS lid,
               COALESCE(SUM(CASE WHEN w.tran_date < p_from
                                 THEN CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END END), 0) AS pre_net,
               COALESCE(SUM(CASE WHEN w.tran_date BETWEEN p_from AND p_to AND w.dr_cr = 'Dr' THEN w.amount END), 0) AS p_dr,
               COALESCE(SUM(CASE WHEN w.tran_date BETWEEN p_from AND p_to AND w.dr_cr = 'Cr' THEN w.amount END), 0) AS p_cr
          FROM wacc_tran w
         WHERE w.company_id = p_company AND w.tran_date <= p_to
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
         GROUP BY w.bcode, w.ledger_id
    ),
    calc AS (
        SELECT b.branch_code, b.branch_name, b.lid, b.lname, b.gname, b.nat,
               b.open_net + COALESCE(m.pre_net, 0) AS open_n,
               COALESCE(m.p_dr, 0) AS p_dr,
               COALESCE(m.p_cr, 0) AS p_cr
          FROM base b
          LEFT JOIN mv m ON m.lid = b.lid AND m.branch_code = b.branch_code
    )
    SELECT lid,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN lname || ' (' || branch_name || ')' ELSE lname END,
           gname, nat,
           GREATEST(open_n, 0), GREATEST(-open_n, 0),
           p_dr, p_cr,
           GREATEST(open_n + p_dr - p_cr, 0), GREATEST(-(open_n + p_dr - p_cr), 0)
      FROM calc CROSS JOIN branch_count
     ORDER BY nat, gname, lname, branch_name
$$;

CREATE OR REPLACE FUNCTION fn_rpt_profit_loss(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (pl_section TEXT, pl_group TEXT, pl_ledger TEXT, pl_amount NUMERIC)
LANGUAGE sql STABLE AS $$
    WITH x AS (
        SELECT ag.nature::TEXT AS nat, ag.group_name::TEXT AS grp, al.ledger_name::TEXT AS led,
               SUM(CASE WHEN w.dr_cr = 'Cr' THEN w.amount ELSE -w.amount END) AS cr_net
          FROM wacc_tran w
          JOIN acc_ledger al ON al.ledger_id = w.ledger_id
          JOIN acc_account_group ag ON ag.group_id = w.ledger_group_id
         WHERE w.company_id = p_company
           AND w.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
           AND ag.nature IN ('INCOME', 'EXPENSE')
         GROUP BY ag.nature, ag.group_name, al.ledger_name
    ),
    rws AS (
        SELECT nat AS sec, grp, led,
               CASE WHEN nat = 'INCOME' THEN cr_net ELSE -cr_net END AS amt
          FROM x
    )
    SELECT sec, grp, led, amt FROM rws
    UNION ALL
    SELECT 'TOTAL INCOME', NULL, NULL, COALESCE(SUM(amt) FILTER (WHERE sec = 'INCOME'), 0) FROM rws
    UNION ALL
    SELECT 'TOTAL EXPENSE', NULL, NULL, COALESCE(SUM(amt) FILTER (WHERE sec = 'EXPENSE'), 0) FROM rws
    UNION ALL
    SELECT 'NET PROFIT', NULL, NULL,
           COALESCE(SUM(CASE WHEN sec = 'INCOME' THEN amt ELSE -amt END), 0) FROM rws
$$;

CREATE OR REPLACE FUNCTION fn_rpt_balance_sheet(
    p_company INT, p_fy_start DATE, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (bs_side TEXT, bs_group TEXT, bs_ledger TEXT, bs_amount NUMERIC)
LANGUAGE sql STABLE AS $$
    WITH branches AS (
        SELECT b.bcode, b.branch_name
          FROM tbl_branch_master b
         WHERE b.company_id = p_company AND b.is_active
           AND (p_bcode IS NULL OR b.bcode = p_bcode)
    ),
    branch_count AS (
        SELECT count(*) AS total FROM branches
    ),
    mv AS (
        SELECT w.bcode, w.ledger_id,
               SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END) AS net
          FROM wacc_tran w
         WHERE w.company_id = p_company AND w.tran_date <= p_as_on
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
         GROUP BY w.bcode, w.ledger_id
    ),
    bal AS (
        SELECT branch.bcode, branch.branch_name,
               ag.nature::TEXT AS nat, ag.group_name::TEXT AS grp, al.ledger_name::TEXT AS led,
               CASE WHEN al.bcode = branch.bcode
                    THEN CASE WHEN al.opening_balance_type = 'Dr'
                              THEN al.opening_balance ELSE -al.opening_balance END
                    ELSE 0 END + COALESCE(mv.net, 0) AS net
          FROM branches branch
          JOIN acc_ledger al
            ON al.company_id = p_company AND al.is_active
          JOIN acc_account_group ag ON ag.group_id = al.group_id
          LEFT JOIN mv ON mv.bcode = branch.bcode AND mv.ledger_id = al.ledger_id
         WHERE (al.bcode = branch.bcode OR mv.ledger_id IS NOT NULL)
           AND ag.nature IN ('ASSET', 'LIABILITY')
    ),
    pl AS (
        SELECT branch.bcode, branch.branch_name,
               -COALESCE(SUM(
                   CASE WHEN ag.group_id IS NOT NULL
                        THEN CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END
                   END), 0) AS profit
          FROM branches branch
          LEFT JOIN wacc_tran w
            ON w.company_id = p_company AND w.bcode = branch.bcode
           AND w.tran_date BETWEEN p_fy_start AND p_as_on
          LEFT JOIN acc_account_group ag
            ON ag.group_id = w.ledger_group_id
           AND ag.nature IN ('INCOME', 'EXPENSE')
         GROUP BY branch.bcode, branch.branch_name
    ),
    tot AS (
        SELECT branch.bcode, branch.branch_name,
               COALESCE(SUM(CASE WHEN bal.nat = 'LIABILITY' THEN -bal.net ELSE 0 END), 0) AS liab,
               COALESCE(SUM(CASE WHEN bal.nat = 'ASSET' THEN bal.net ELSE 0 END), 0) AS assets
          FROM branches branch
          LEFT JOIN bal ON bal.bcode = branch.bcode
         GROUP BY branch.bcode, branch.branch_name
    )
    SELECT 'ASSETS'::TEXT, grp,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN led || ' (' || branch_name || ')' ELSE led END,
           net
      FROM bal CROSS JOIN branch_count
     WHERE nat = 'ASSET'
    UNION ALL
    SELECT 'LIABILITIES', grp,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN led || ' (' || branch_name || ')' ELSE led END,
           -net
      FROM bal CROSS JOIN branch_count
     WHERE nat = 'LIABILITY'
    UNION ALL
    SELECT 'LIABILITIES', 'Profit & Loss A/c',
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN 'Profit for period (' || pl.branch_name || ')'
                ELSE 'Profit for period' END,
           pl.profit
      FROM pl CROSS JOIN branch_count
    UNION ALL
    SELECT 'TOTAL ASSETS', NULL,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN tot.branch_name ELSE NULL END,
           tot.assets
      FROM tot CROSS JOIN branch_count
    UNION ALL
    SELECT 'TOTAL LIABILITIES', NULL,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN tot.branch_name ELSE NULL END,
           tot.liab + pl.profit
      FROM tot
      JOIN pl ON pl.bcode = tot.bcode
      CROSS JOIN branch_count
$$;

CREATE OR REPLACE FUNCTION fn_rpt_income_expense(
    p_company INT, p_from DATE, p_to DATE,
    p_nature TEXT DEFAULT NULL, p_cost_center INT DEFAULT NULL,
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (ie_nature TEXT, ie_group TEXT, ie_category TEXT, ie_ledger TEXT,
               ie_amount NUMERIC, ie_txn_count BIGINT)
LANGUAGE sql STABLE AS $$
    SELECT ag.nature::TEXT,
           ag.group_name::TEXT,
           COALESCE(w.category_tag, '(uncategorised)')::TEXT,
           al.ledger_name::TEXT,
           SUM(CASE WHEN ag.nature = 'INCOME'
                    THEN CASE WHEN w.dr_cr = 'Cr' THEN w.amount ELSE -w.amount END
                    ELSE CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END END),
           COUNT(DISTINCT w.voucher_id)
      FROM wacc_tran w
      JOIN acc_account_group ag ON ag.group_id = w.ledger_group_id
      JOIN acc_ledger al ON al.ledger_id = w.ledger_id
     WHERE w.company_id = p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND ag.nature IN ('INCOME', 'EXPENSE')
       AND (p_nature IS NULL OR ag.nature = p_nature)
       AND (p_cost_center IS NULL OR w.cost_center_id = p_cost_center)
       AND (p_bcode IS NULL OR w.bcode = p_bcode)
     GROUP BY 1, 2, 3, 4
     ORDER BY 1, 2, 3, 4
$$;

CREATE OR REPLACE FUNCTION fn_rpt_period_summary(
    p_company INT, p_from DATE, p_to DATE, p_interval TEXT DEFAULT 'MONTH',
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (ps_period_start DATE, ps_income NUMERIC, ps_expense NUMERIC, ps_net NUMERIC)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF upper(p_interval) NOT IN ('DAY', 'WEEK', 'MONTH', 'QUARTER', 'YEAR') THEN
        RAISE EXCEPTION 'Interval must be DAY, WEEK, MONTH, QUARTER or YEAR';
    END IF;

    RETURN QUERY
        SELECT date_trunc(lower(p_interval), w.tran_date::TIMESTAMP)::DATE,
               COALESCE(SUM(CASE WHEN ag.nature = 'INCOME'
                                 THEN CASE WHEN w.dr_cr = 'Cr' THEN w.amount ELSE -w.amount END END), 0),
               COALESCE(SUM(CASE WHEN ag.nature = 'EXPENSE'
                                 THEN CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END END), 0),
               COALESCE(SUM(CASE WHEN ag.nature = 'INCOME'
                                 THEN CASE WHEN w.dr_cr = 'Cr' THEN w.amount ELSE -w.amount END
                                 WHEN ag.nature = 'EXPENSE'
                                 THEN CASE WHEN w.dr_cr = 'Dr' THEN -w.amount ELSE w.amount END END), 0)
          FROM wacc_tran w
          JOIN acc_account_group ag ON ag.group_id = w.ledger_group_id
         WHERE w.company_id = p_company
           AND w.tran_date BETWEEN p_from AND p_to
           AND ag.nature IN ('INCOME', 'EXPENSE')
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
         GROUP BY 1
         ORDER BY 1;
END $$;


-- ---------------------------------------------------------------------
-- PART 5 : GST REPORTS
-- ---------------------------------------------------------------------

CREATE OR REPLACE FUNCTION fn_rpt_gst_summary(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (gst_direction TEXT, gst_rate NUMERIC, gst_invoice_count BIGINT,
               gst_taxable NUMERIC, gst_cgst NUMERIC, gst_sgst NUMERIC,
               gst_igst NUMERIC, gst_total_tax NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT CASE v.voucher_type WHEN 'SALE' THEN 'OUTWARD (SALES)' ELSE 'INWARD (PURCHASES)' END,
           (d.cgst_rate + d.sgst_rate + d.igst_rate),
           COUNT(DISTINCT v.voucher_id),
           SUM(d.taxable_value),
           SUM(d.cgst_amount),
           SUM(d.sgst_amount),
           SUM(d.igst_amount),
           SUM(d.cgst_amount + d.sgst_amount + d.igst_amount)
      FROM tbl_voucher_item_details d
      JOIN tbl_voucher_master v ON v.voucher_id = d.voucher_id
     WHERE v.company_id = p_company
       AND v.voucher_status = 'POSTED'
       AND v.voucher_type IN ('SALE', 'PURCHASE')
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     GROUP BY 1, 2
     ORDER BY 1, 2
$$;

-- HSN-wise summary. p_direction is 'SALE' or 'PURCHASE'.
CREATE OR REPLACE FUNCTION fn_rpt_gst_hsn(
    p_company INT, p_direction TEXT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (hsn_code TEXT, hsn_description TEXT, hsn_uqc TEXT, hsn_qty NUMERIC,
               hsn_taxable NUMERIC, hsn_cgst NUMERIC, hsn_sgst NUMERIC,
               hsn_igst NUMERIC, hsn_total_tax NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT COALESCE(i.hsn_sac_code, 'NA')::TEXT,
           i.item_name::TEXT,
           i.primary_unit::TEXT,
           SUM(d.qty_primary),
           SUM(d.taxable_value),
           SUM(d.cgst_amount),
           SUM(d.sgst_amount),
           SUM(d.igst_amount),
           SUM(d.cgst_amount + d.sgst_amount + d.igst_amount)
      FROM tbl_voucher_item_details d
      JOIN tbl_voucher_master v ON v.voucher_id = d.voucher_id
      JOIN tbl_item_master i ON i.item_id = d.item_id
     WHERE v.company_id = p_company
       AND v.voucher_status = 'POSTED'
       AND v.voucher_type = p_direction
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     GROUP BY 1, 2, 3
     ORDER BY 1, 2
$$;

-- GSTR-1 B2B register: sales to customers that have a GSTIN.
CREATE OR REPLACE FUNCTION fn_rpt_gstr1_b2b(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (b2b_voucher_no TEXT, b2b_date DATE, b2b_customer TEXT, b2b_gstin TEXT,
               b2b_place TEXT, b2b_taxable NUMERIC, b2b_cgst NUMERIC, b2b_sgst NUMERIC,
               b2b_igst NUMERIC, b2b_invoice_value NUMERIC, b2b_reverse_charge BOOLEAN)
LANGUAGE sql STABLE AS $$
    SELECT v.voucher_no::TEXT,
           v.voucher_date,
           m.customer_name::TEXT,
           cd.gstin_uin::TEXT,
           v.place_of_supply::TEXT,
           v.taxable_amount,
           v.cgst_amount,
           v.sgst_amount,
           v.igst_amount,
           v.transaction_amount,
           FALSE
      FROM tbl_voucher_master v
      JOIN tbl_customer_master m ON m.customer_id = v.customer_id
      JOIN tbl_customer_details cd ON cd.customer_id = m.customer_id
     WHERE v.company_id = p_company
       AND v.voucher_type = 'SALE'
       AND v.voucher_status = 'POSTED'
       AND cd.gstin_uin IS NOT NULL
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     ORDER BY v.voucher_date, v.voucher_no
$$;


-- ---------------------------------------------------------------------
-- PART 6 : PARTY, RECEIVABLE AND STOCK REPORTS
-- ---------------------------------------------------------------------

-- Net balance per customer or vendor as on a date.
-- Dr balance on a customer = receivable. Cr balance on a vendor = payable.
CREATE OR REPLACE FUNCTION fn_rpt_party_balance(
    p_company INT, p_party_type TEXT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (po_party_id INT, po_party_name TEXT, po_balance NUMERIC, po_dr_cr TEXT)
LANGUAGE sql STABLE AS $$
    WITH branches AS (
        SELECT b.bcode, b.branch_name
          FROM tbl_branch_master b
         WHERE b.company_id = p_company AND b.is_active
           AND (p_bcode IS NULL OR b.bcode = p_bcode)
    ),
    branch_count AS (
        SELECT count(*) AS total FROM branches
    ),
    parties AS (
        SELECT c.customer_id AS pid, c.customer_name AS pname, c.linked_ledger_id AS lid
          FROM tbl_customer_master c
         WHERE c.company_id = p_company AND c.is_active AND p_party_type = 'CUSTOMER'
        UNION ALL
        SELECT v.vendor_id, v.vendor_name, v.linked_ledger_id
          FROM tbl_vendor_master v
         WHERE v.company_id = p_company AND v.is_active AND p_party_type = 'VENDOR'
    ),
    bal AS (
        SELECT branch.bcode, branch.branch_name, p.pid, p.pname::TEXT AS pname,
               CASE WHEN al.bcode = branch.bcode
                    THEN CASE WHEN al.opening_balance_type = 'Dr'
                              THEN al.opening_balance ELSE -al.opening_balance END
                    ELSE 0 END
               + COALESCE(SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END), 0) AS net
          FROM branches branch
          CROSS JOIN parties p
          JOIN acc_ledger al
            ON al.ledger_id = p.lid AND al.company_id = p_company
          LEFT JOIN wacc_tran w
            ON w.company_id = p_company AND w.ledger_id = p.lid
           AND w.bcode = branch.bcode AND w.tran_date <= p_as_on
         WHERE al.bcode = branch.bcode OR w.tran_id IS NOT NULL
         GROUP BY branch.bcode, branch.branch_name, p.pid, p.pname,
                  al.bcode, al.opening_balance, al.opening_balance_type
    )
    SELECT pid,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN pname || ' (' || branch_name || ')' ELSE pname END,
           ABS(net), CASE WHEN net >= 0 THEN 'Dr' ELSE 'Cr' END
      FROM bal CROSS JOIN branch_count
     WHERE net <> 0
     ORDER BY pname, branch_name
$$;

-- Receivable aging by bill. Receipts are allocated oldest bill first (FIFO).
CREATE OR REPLACE FUNCTION fn_rpt_receivable_aging(
    p_company INT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (ra_customer_id INT, ra_customer TEXT, ra_voucher_no TEXT, ra_bill_date DATE,
               ra_bill_amount NUMERIC, ra_unpaid NUMERIC, ra_days INT, ra_bucket TEXT)
LANGUAGE sql STABLE AS $$
    WITH bills AS (
        SELECT v.customer_id AS cid, v.bcode, v.voucher_no::TEXT AS vno, v.voucher_date AS vdate,
               v.transaction_amount AS amt, v.paid_amount AS bill_paid,
               v.transaction_amount - v.paid_amount AS open_amount,
               SUM(v.transaction_amount - v.paid_amount)
                   OVER (PARTITION BY v.customer_id, v.bcode
                         ORDER BY v.voucher_date, v.voucher_id)
               - (v.transaction_amount - v.paid_amount) AS cum_before
          FROM tbl_voucher_master v
         WHERE v.company_id = p_company
           AND v.voucher_type = 'SALE'
           AND v.voucher_status = 'POSTED'
           AND v.voucher_date <= p_as_on
           AND v.customer_id IS NOT NULL
           AND (p_bcode IS NULL OR v.bcode = p_bcode)
    ),
    received AS (
        SELECT v.customer_id AS cid, v.bcode, SUM(v.transaction_amount) AS rec
          FROM tbl_voucher_master v
         WHERE v.company_id = p_company
           AND v.voucher_type = 'RECEIPT'
           AND v.voucher_status = 'POSTED'
           AND v.voucher_date <= p_as_on
           AND (p_bcode IS NULL OR v.bcode = p_bcode)
         GROUP BY v.customer_id, v.bcode
    ),
    alloc AS (
        SELECT b.cid, b.bcode, b.vno, b.vdate, b.amt,
               b.bill_paid
                 + LEAST(b.open_amount, GREATEST(0, COALESCE(r.rec, 0) - b.cum_before)) AS paid
          FROM bills b
          LEFT JOIN received r ON r.cid = b.cid AND r.bcode = b.bcode
    )
    SELECT a.cid, m.customer_name::TEXT, a.vno, a.vdate, a.amt, a.amt - a.paid,
           (p_as_on - a.vdate),
           CASE WHEN p_as_on - a.vdate <= 30 THEN '0-30'
                WHEN p_as_on - a.vdate <= 60 THEN '31-60'
                WHEN p_as_on - a.vdate <= 90 THEN '61-90'
                ELSE '90+' END
      FROM alloc a
      JOIN tbl_customer_master m ON m.customer_id = a.cid
     WHERE a.amt - a.paid > 0
     ORDER BY m.customer_name, a.vdate
$$;

-- Item-wise stock movement with running balance.
CREATE OR REPLACE FUNCTION fn_rpt_stock_register(
    p_company INT, p_item INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (sr_date DATE, sr_voucher_no TEXT, sr_type TEXT, sr_in NUMERIC,
               sr_out NUMERIC, sr_balance NUMERIC, sr_rate NUMERIC)
LANGUAGE plpgsql STABLE AS $$
DECLARE v_open NUMERIC;
BEGIN
    v_open := COALESCE((SELECT SUM(s.qty) FROM tbl_stock_tran s
                         WHERE s.company_id = p_company AND s.item_id = p_item
                           AND s.tran_date < p_from
                           AND (p_bcode IS NULL OR s.bcode = p_bcode)), 0);

    RETURN QUERY SELECT p_from, NULL::TEXT, 'Opening'::TEXT,
                        NULL::NUMERIC, NULL::NUMERIC, v_open, NULL::NUMERIC;

    RETURN QUERY
        SELECT s.tran_date, v.voucher_no::TEXT, s.tran_type::TEXT,
               CASE WHEN s.qty > 0 THEN s.qty END,
               CASE WHEN s.qty < 0 THEN -s.qty END,
               v_open + SUM(s.qty) OVER (ORDER BY s.tran_date, s.stock_tran_id),
               s.rate
          FROM tbl_stock_tran s
          LEFT JOIN tbl_voucher_master v ON v.voucher_id = s.voucher_id
         WHERE s.company_id = p_company AND s.item_id = p_item
           AND s.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR s.bcode = p_bcode)
         ORDER BY s.tran_date, s.stock_tran_id;
END $$;

-- Closing stock, reorder status and valuation per item as on a date.
CREATE OR REPLACE FUNCTION fn_rpt_stock_summary(
    p_company INT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (is_item_id INT, is_item TEXT, is_unit TEXT, is_closing_qty NUMERIC,
               is_reorder_level NUMERIC, is_below_reorder BOOLEAN, is_valuation NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT i.item_id, i.item_name::TEXT, i.primary_unit::TEXT, s.qty,
           i.reorder_level, s.qty <= i.reorder_level,
           ROUND(s.qty * i.purchase_rate, 2)
      FROM tbl_item_master i
      CROSS JOIN LATERAL (SELECT fn_get_stock_on(p_company, i.item_id, p_as_on, p_bcode) AS qty) s
     WHERE i.company_id = p_company AND i.is_active
     ORDER BY i.item_name
$$;


-- ---------------------------------------------------------------------
-- PART 7 : FLEET, LOAN, COMPLIANCE, AUDIT AND BANK
-- ---------------------------------------------------------------------

-- Per-vehicle profit. Vehicle is set only on income and expense lines.
CREATE OR REPLACE FUNCTION fn_rpt_vehicle_profit(
    p_company INT, p_vehicle INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (vp_vehicle_no TEXT, vp_trip_income NUMERIC, vp_fuel NUMERIC,
               vp_maintenance NUMERIC, vp_loan_interest NUMERIC, vp_other_expense NUMERIC,
               vp_total_expense NUMERIC, vp_net_profit NUMERIC)
LANGUAGE sql STABLE AS $$
    WITH t AS (
        SELECT ag.nature AS nat, w.category_tag AS cat,
               CASE WHEN ag.nature = 'INCOME'
                    THEN CASE WHEN w.dr_cr = 'Cr' THEN w.amount ELSE -w.amount END
                    ELSE CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END END AS amt
          FROM wacc_tran w
          JOIN acc_account_group ag ON ag.group_id = w.ledger_group_id
         WHERE w.company_id = p_company
           AND w.vehicle_id = p_vehicle
           AND w.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
           AND ag.nature IN ('INCOME', 'EXPENSE')
    )
    SELECT v.vehicle_no::TEXT,
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'INCOME'), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE' AND t.cat = 'FUEL'), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE' AND t.cat = 'MAINTENANCE'), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE' AND t.cat = 'Loan Interest'), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE'
                                         AND COALESCE(t.cat, '') NOT IN ('FUEL', 'MAINTENANCE', 'Loan Interest')), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE'), 0),
           COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'INCOME'), 0)
             - COALESCE(SUM(t.amt) FILTER (WHERE t.nat = 'EXPENSE'), 0)
      FROM tbl_vehicle_master v
      LEFT JOIN t ON TRUE
     WHERE v.vehicle_id = p_vehicle AND v.company_id = p_company
     GROUP BY v.vehicle_no
$$;

-- Loan position as on a date. lo_schedule_outstanding should equal lo_ledger_balance.
CREATE OR REPLACE FUNCTION fn_rpt_loan_balance(
    p_company INT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (lo_loan_id INT, lo_loan_name TEXT, lo_loan_type TEXT, lo_principal NUMERIC,
               lo_emi NUMERIC, lo_paid_installments INT, lo_total_installments INT,
               lo_schedule_outstanding NUMERIC, lo_ledger_balance NUMERIC,
               lo_next_emi_date DATE, lo_status TEXT)
LANGUAGE sql STABLE AS $$
    SELECT l.loan_id, l.loan_name::TEXT, l.loan_type::TEXT, l.principal_amount, l.emi_amount,
           l.paid_installments, l.total_installments, l.outstanding_principal,
           -COALESCE((SELECT SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END)
                        FROM wacc_tran w
                        WHERE w.company_id = p_company
                          AND w.ledger_id = l.principal_ledger_id
                          AND w.tran_date <= p_as_on
                          AND (p_bcode IS NULL OR w.bcode = p_bcode)), 0),
           l.next_emi_date, l.loan_status::TEXT
      FROM tbl_loanmaster l
     WHERE l.company_id = p_company
       AND (p_bcode IS NULL OR EXISTS (
           SELECT 1 FROM wacc_tran branch_tran
            WHERE branch_tran.company_id = p_company
              AND branch_tran.ledger_id = l.principal_ledger_id
              AND branch_tran.tran_date <= p_as_on
              AND branch_tran.bcode = p_bcode))
     ORDER BY l.loan_name
$$;

-- Insurance, permit, fitness and PUC expiries within a window, plus anything already expired.
CREATE OR REPLACE FUNCTION fn_rpt_vehicle_compliance(
    p_company INT, p_as_on DATE, p_days_ahead INT DEFAULT 30, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (ca_vehicle_no TEXT, ca_document TEXT, ca_expiry DATE,
               ca_days_left INT, ca_status TEXT)
LANGUAGE sql STABLE AS $$
    WITH docs AS (
        SELECT v.vehicle_no::TEXT AS vno, 'Insurance'::TEXT AS doc, v.insurance_expiry AS exp
          FROM tbl_vehicle_master v WHERE v.company_id = p_company AND v.is_active
            AND (p_bcode IS NULL OR EXISTS (SELECT 1 FROM tbl_vehicle_trip t
                 WHERE t.company_id = p_company AND t.vehicle_id = v.vehicle_id AND t.bcode = p_bcode))
        UNION ALL
        SELECT v.vehicle_no::TEXT, 'Permit'::TEXT, v.permit_expiry
          FROM tbl_vehicle_master v WHERE v.company_id = p_company AND v.is_active
            AND (p_bcode IS NULL OR EXISTS (SELECT 1 FROM tbl_vehicle_trip t
                 WHERE t.company_id = p_company AND t.vehicle_id = v.vehicle_id AND t.bcode = p_bcode))
        UNION ALL
        SELECT v.vehicle_no::TEXT, 'Fitness'::TEXT, v.fitness_expiry
          FROM tbl_vehicle_master v WHERE v.company_id = p_company AND v.is_active
            AND (p_bcode IS NULL OR EXISTS (SELECT 1 FROM tbl_vehicle_trip t
                 WHERE t.company_id = p_company AND t.vehicle_id = v.vehicle_id AND t.bcode = p_bcode))
        UNION ALL
        SELECT v.vehicle_no::TEXT, 'PUC'::TEXT, v.puc_expiry
          FROM tbl_vehicle_master v WHERE v.company_id = p_company AND v.is_active
            AND (p_bcode IS NULL OR EXISTS (SELECT 1 FROM tbl_vehicle_trip t
                 WHERE t.company_id = p_company AND t.vehicle_id = v.vehicle_id AND t.bcode = p_bcode))
    )
    SELECT vno, doc, exp, (exp - p_as_on)::INT,
           CASE WHEN exp < p_as_on THEN 'EXPIRED' ELSE 'DUE SOON' END
      FROM docs
     WHERE exp IS NOT NULL AND exp <= p_as_on + p_days_ahead
     ORDER BY exp
$$;

-- Audit search. Every argument except company is optional.
CREATE OR REPLACE FUNCTION fn_rpt_audit_log(
    p_company   INT,
    p_table     TEXT DEFAULT NULL,
    p_record    TEXT DEFAULT NULL,
    p_user      INT DEFAULT NULL,
    p_operation TEXT DEFAULT NULL,
    p_from      TIMESTAMPTZ DEFAULT NULL,
    p_to        TIMESTAMPTZ DEFAULT NULL,
    p_bcode     TEXT DEFAULT NULL)
RETURNS TABLE (au_audit_id BIGINT, au_table TEXT, au_record TEXT, au_operation TEXT,
               au_user_id INT, au_ip INET, au_changed_at TIMESTAMPTZ,
               au_old JSONB, au_new JSONB)
LANGUAGE sql STABLE AS $$
    SELECT a.audit_id, a.table_name::TEXT, a.record_id, a.operation_type::TEXT,
           a.user_id, a.ip_address, a.created_at, a.old_data, a.new_data
      FROM tbl_audit_log a
     WHERE a.company_id = p_company
       AND (p_table IS NULL OR a.table_name = p_table)
       AND (p_record IS NULL OR a.record_id = p_record)
       AND (p_user IS NULL OR a.user_id = p_user)
       AND (p_operation IS NULL OR a.operation_type = p_operation)
       AND (p_from IS NULL OR a.created_at >= p_from)
       AND (p_to IS NULL OR a.created_at <= p_to)
       AND (p_bcode IS NULL OR
            COALESCE(a.new_data->>'bcode', a.new_data->>'BCode') = p_bcode OR
            COALESCE(a.old_data->>'bcode', a.old_data->>'BCode') = p_bcode)
     ORDER BY a.created_at DESC, a.audit_id DESC
$$;

-- Book entries on a bank ledger with no matching statement line yet.
CREATE OR REPLACE FUNCTION fn_rpt_bank_unreconciled(
    p_company INT, p_bank_account INT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (ub_tran_id BIGINT, ub_date DATE, ub_voucher_no TEXT, ub_dr_cr TEXT,
               ub_amount NUMERIC, ub_narration TEXT)
LANGUAGE sql STABLE AS $$
    SELECT w.tran_id, w.tran_date, v.voucher_no::TEXT, w.dr_cr::TEXT, w.amount,
           COALESCE(w.narration, v.narration)::TEXT
      FROM wacc_tran w
      JOIN tbl_voucher_master v ON v.voucher_id = w.voucher_id
      JOIN acc_company_bank b ON b.account_id = p_bank_account
                             AND b.linked_ledger_id = w.ledger_id
     WHERE w.company_id = p_company
       AND b.company_id = p_company
       AND (p_bcode IS NULL OR (w.bcode = p_bcode AND b.bcode = p_bcode))
       AND v.voucher_status = 'POSTED'
       AND w.tran_date <= p_as_on
       AND NOT EXISTS (SELECT 1 FROM tbl_bank_reconciliation r
                        WHERE r.matched_tran_id = w.tran_id)
     ORDER BY w.tran_date, w.tran_id
$$;


-- =====================================================================
-- END OF fn.txt  (next: sp.txt)
-- =====================================================================

-- Dashboard functions
-- Dashboard aggregates. Existing report and ledger functions are reused.

CREATE OR REPLACE FUNCTION fn_dash_sales_purchase(
    p_company INT,
    p_from DATE,
    p_to DATE,
    p_interval TEXT,
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (period_start DATE, sales NUMERIC, purchases NUMERIC)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 THEN
        RAISE EXCEPTION 'Company ID must be positive';
    END IF;
    IF p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A valid dashboard date range is required';
    END IF;
    IF p_interval IS NULL OR upper(p_interval) NOT IN ('DAY', 'WEEK', 'MONTH') THEN
        RAISE EXCEPTION 'Interval must be DAY, WEEK or MONTH';
    END IF;

    RETURN QUERY
        SELECT date_trunc(lower(p_interval), v.voucher_date::TIMESTAMP)::DATE,
               COALESCE(SUM(v.transaction_amount) FILTER (WHERE v.voucher_type = 'SALE'), 0),
               COALESCE(SUM(v.transaction_amount) FILTER (WHERE v.voucher_type = 'PURCHASE'), 0)
          FROM tbl_voucher_master v
         WHERE v.company_id = p_company
           AND v.voucher_date BETWEEN p_from AND p_to
           AND v.voucher_status = 'POSTED'
           AND v.voucher_type IN ('SALE', 'PURCHASE')
           AND (p_bcode IS NULL OR v.bcode = p_bcode)
         GROUP BY 1
         ORDER BY 1;
END $$;

CREATE OR REPLACE FUNCTION fn_dash_kpis(
    p_company INT,
    p_from DATE,
    p_to DATE,
    p_as_on DATE,
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    sales NUMERIC,
    purchases NUMERIC,
    income NUMERIC,
    expenses NUMERIC,
    net_profit NUMERIC,
    cash_bank NUMERIC,
    receivables NUMERIC,
    payables NUMERIC)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 THEN
        RAISE EXCEPTION 'Company ID must be positive';
    END IF;
    IF p_from IS NULL OR p_to IS NULL OR p_from > p_to OR p_as_on IS NULL THEN
        RAISE EXCEPTION 'A valid dashboard date range and as-on date are required';
    END IF;

    RETURN QUERY
        WITH voucher_totals AS (
            SELECT COALESCE(SUM(v.transaction_amount)
                                FILTER (WHERE v.voucher_type = 'SALE'), 0) AS sales,
                   COALESCE(SUM(v.transaction_amount)
                                FILTER (WHERE v.voucher_type = 'PURCHASE'), 0) AS purchases
              FROM tbl_voucher_master v
             WHERE v.company_id = p_company
               AND v.voucher_date BETWEEN p_from AND p_to
               AND v.voucher_status = 'POSTED'
               AND v.voucher_type IN ('SALE', 'PURCHASE')
               AND (p_bcode IS NULL OR v.bcode = p_bcode)
        ),
        profit_totals AS (
            SELECT COALESCE(SUM(pl.pl_amount)
                                FILTER (WHERE pl.pl_section = 'TOTAL INCOME'), 0) AS income,
                   COALESCE(SUM(pl.pl_amount)
                                FILTER (WHERE pl.pl_section = 'TOTAL EXPENSE'), 0) AS expenses,
                   COALESCE(SUM(pl.pl_amount)
                                FILTER (WHERE pl.pl_section = 'NET PROFIT'), 0) AS net_profit
              FROM fn_rpt_profit_loss(p_company, p_from, p_to, p_bcode) pl
        ),
        balance_totals AS (
            SELECT COALESCE(SUM(tb.tb_close_dr - tb.tb_close_cr)
                                FILTER (WHERE tb.tb_group IN ('Cash-in-Hand', 'Bank Accounts')), 0) AS cash_bank,
                   COALESCE(SUM(tb.tb_close_dr)
                                FILTER (WHERE EXISTS (
                                    SELECT 1
                                      FROM tbl_customer_master c
                                     WHERE c.company_id = p_company
                                       AND c.linked_ledger_id = tb.tb_ledger_id)), 0) AS receivables,
                   COALESCE(SUM(tb.tb_close_cr)
                                FILTER (WHERE EXISTS (
                                    SELECT 1
                                      FROM tbl_vendor_master v
                                     WHERE v.company_id = p_company
                                       AND v.linked_ledger_id = tb.tb_ledger_id)), 0) AS payables
              FROM fn_rpt_trial_balance(p_company, p_as_on, p_as_on, p_bcode) tb
        )
        SELECT vt.sales, vt.purchases,
               pt.income, pt.expenses, pt.net_profit,
               bt.cash_bank, bt.receivables, bt.payables
          FROM voucher_totals vt
          CROSS JOIN profit_totals pt
          CROSS JOIN balance_totals bt;
END $$;

CREATE OR REPLACE FUNCTION fn_dash_bank_balances(
    p_company INT, p_as_on DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    account_id INT,
    bank_name TEXT,
    account_no TEXT,
    balance NUMERIC,
    dr_cr TEXT)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 THEN
        RAISE EXCEPTION 'Company ID must be positive';
    END IF;
    IF p_as_on IS NULL THEN
        RAISE EXCEPTION 'An as-on date is required';
    END IF;

    RETURN QUERY
        WITH bank_net AS (
            SELECT b.account_id,
                   b.bank_name::TEXT AS bank_name,
                   b.account_no::TEXT AS account_no,
                   COALESCE(CASE WHEN p_bcode IS NOT NULL AND l.bcode <> p_bcode THEN 0
                                 WHEN l.opening_balance_type = 'Dr'
                                 THEN l.opening_balance ELSE -l.opening_balance END, 0)
                   + COALESCE(SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END), 0) AS net_balance
              FROM acc_company_bank b
              LEFT JOIN acc_ledger l
                ON l.ledger_id = b.linked_ledger_id
               AND l.company_id = b.company_id
              LEFT JOIN wacc_tran w
                ON w.company_id = b.company_id
               AND w.ledger_id = l.ledger_id
               AND w.tran_date <= p_as_on
               AND (p_bcode IS NULL OR w.bcode = p_bcode)
             WHERE b.company_id = p_company
               AND b.is_active
               AND (p_bcode IS NULL OR b.bcode = p_bcode)
             GROUP BY b.account_id, b.bank_name, b.account_no,
                      l.bcode, l.opening_balance, l.opening_balance_type
        )
        SELECT bn.account_id,
               bn.bank_name,
               bn.account_no,
               ABS(bn.net_balance),
               CASE WHEN bn.net_balance < 0 THEN 'Cr' ELSE 'Dr' END::TEXT
          FROM bank_net bn
         ORDER BY bn.bank_name, bn.account_no, bn.account_id;
END $$;

-- Verification examples (use a company and date range present in the database):
-- SELECT * FROM fn_dash_sales_purchase(1, DATE '2026-01-01', DATE '2026-11-27', 'MONTH');
-- SELECT * FROM fn_dash_kpis(1, DATE '2026-01-01', DATE '2026-11-27', DATE '2026-11-27');
-- SELECT account_id, balance, dr_cr FROM fn_dash_bank_balances(1, DATE '2026-11-27');

CREATE OR REPLACE FUNCTION fn_rpt_cash_book(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    cb_date DATE,
    cb_voucher_no TEXT,
    cb_ledger_id INT,
    cb_ledger_name TEXT,
    cb_dr NUMERIC,
    cb_cr NUMERIC,
    cb_balance NUMERIC,
    cb_narration TEXT)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 OR p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A company and valid cash-book date range are required';
    END IF;

    RETURN QUERY
    WITH cash_ledgers AS (
        SELECT l.ledger_id, l.ledger_name,
               CASE WHEN p_bcode IS NOT NULL AND l.bcode <> p_bcode THEN 0
                    WHEN l.opening_balance_type = 'Dr'
                    THEN l.opening_balance ELSE -l.opening_balance END
               + COALESCE(SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END)
                          FILTER (WHERE w.tran_date < p_from), 0) AS opening_net
          FROM acc_ledger l
          JOIN acc_account_group g ON g.group_id = l.group_id
         LEFT JOIN wacc_tran w
            ON w.company_id = l.company_id AND w.ledger_id = l.ledger_id
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
         LEFT JOIN tbl_voucher_master v
            ON v.voucher_id = w.voucher_id AND v.voucher_status = 'POSTED'
         WHERE l.company_id = p_company
           AND g.company_id = p_company
           AND g.group_name = 'Cash-in-Hand'
           AND l.is_active
           AND (p_bcode IS NULL OR l.bcode = p_bcode OR EXISTS (
               SELECT 1
                 FROM wacc_tran branch_w
                 JOIN tbl_voucher_master branch_v
                   ON branch_v.company_id = branch_w.company_id
                  AND branch_v.voucher_id = branch_w.voucher_id
                WHERE branch_w.company_id = p_company
                  AND branch_w.ledger_id = l.ledger_id
                  AND branch_w.bcode = p_bcode
                  AND branch_w.tran_date <= p_to
                  AND branch_v.voucher_status = 'POSTED'
           ))
           AND (w.tran_id IS NULL OR v.voucher_id IS NOT NULL)
         GROUP BY l.ledger_id, l.ledger_name, l.opening_balance, l.opening_balance_type
    ),
    entries AS (
        SELECT w.tran_id, w.tran_date, v.voucher_no::TEXT AS voucher_no,
               w.ledger_id, w.amount,
               CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END AS net_change,
               w.dr_cr::TEXT AS dr_cr, COALESCE(w.narration, v.narration)::TEXT AS narration
          FROM wacc_tran w
          JOIN tbl_voucher_master v ON v.voucher_id = w.voucher_id
         WHERE w.company_id = p_company
           AND v.voucher_status = 'POSTED'
           AND w.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
           AND EXISTS (SELECT 1 FROM cash_ledgers c WHERE c.ledger_id = w.ledger_id)
    ),
    book_rows AS (
        SELECT 0 AS row_order, NULL::BIGINT AS tran_id, p_from AS tran_date,
              'OPENING'::TEXT AS voucher_no, c.ledger_id, c.ledger_name,
              abs(c.opening_net) AS amount,
              CASE WHEN c.opening_net < 0 THEN 'Cr' ELSE 'Dr' END::TEXT AS dr_cr,
              0::NUMERIC AS net_change, 'Opening balance'::TEXT AS narration,
              c.opening_net
          FROM cash_ledgers c
        UNION ALL
        SELECT 1, e.tran_id, e.tran_date, e.voucher_no, e.ledger_id, c.ledger_name,
              e.amount, e.dr_cr, e.net_change, e.narration, c.opening_net
          FROM entries e
          JOIN cash_ledgers c ON c.ledger_id = e.ledger_id
    )
    SELECT e.tran_date, e.voucher_no, e.ledger_id, e.ledger_name::TEXT,
           CASE WHEN e.dr_cr = 'Dr' THEN e.amount ELSE 0 END,
           CASE WHEN e.dr_cr = 'Cr' THEN e.amount ELSE 0 END,
           e.opening_net + SUM(e.net_change) OVER (
              PARTITION BY e.ledger_id ORDER BY e.tran_date, e.row_order, e.tran_id),
           e.narration
      FROM book_rows e
     ORDER BY e.tran_date, e.ledger_id, e.row_order, e.tran_id;
END $$;

CREATE OR REPLACE FUNCTION fn_rpt_bank_book(
    p_company INT, p_bank_id INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    bb_date DATE,
    bb_voucher_no TEXT,
    bb_ledger_id INT,
    bb_ledger_name TEXT,
    bb_dr NUMERIC,
    bb_cr NUMERIC,
    bb_balance NUMERIC,
    bb_narration TEXT)
LANGUAGE plpgsql STABLE AS $$
DECLARE v_ledger INT;
BEGIN
    IF p_company IS NULL OR p_company <= 0 OR p_bank_id IS NULL
       OR p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A company, bank account and valid bank-book date range are required';
    END IF;

    SELECT linked_ledger_id INTO v_ledger
      FROM acc_company_bank
     WHERE account_id = p_bank_id AND company_id = p_company AND is_active
       AND (p_bcode IS NULL OR bcode = p_bcode);
    IF v_ledger IS NULL THEN
        RAISE EXCEPTION 'Active bank account % not found for company %', p_bank_id, p_company;
    END IF;

    RETURN QUERY
    WITH bank_opening AS (
        SELECT b.linked_ledger_id AS ledger_id, l.ledger_name,
               CASE WHEN b.opening_balance_type = 'Dr'
                    THEN b.opening_balance ELSE -b.opening_balance END
               + COALESCE(SUM(CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END)
                          FILTER (WHERE w.tran_date < p_from), 0) AS opening_net
          FROM acc_company_bank b
          JOIN acc_ledger l ON l.ledger_id = b.linked_ledger_id AND l.company_id = b.company_id
          LEFT JOIN wacc_tran w ON w.company_id = b.company_id AND w.ledger_id = b.linked_ledger_id
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
          LEFT JOIN tbl_voucher_master v
            ON v.voucher_id = w.voucher_id AND v.voucher_status = 'POSTED'
         WHERE b.account_id = p_bank_id AND b.company_id = p_company
           AND (p_bcode IS NULL OR b.bcode = p_bcode)
           AND (w.tran_id IS NULL OR v.voucher_id IS NOT NULL)
         GROUP BY b.linked_ledger_id, l.ledger_name,
                  b.opening_balance, b.opening_balance_type
    ),
    entries AS (
        SELECT w.tran_id, w.tran_date, v.voucher_no::TEXT AS voucher_no,
               w.ledger_id, w.amount,
               CASE WHEN w.dr_cr = 'Dr' THEN w.amount ELSE -w.amount END AS net_change,
               w.dr_cr::TEXT AS dr_cr, COALESCE(w.narration, v.narration)::TEXT AS narration
          FROM wacc_tran w
          JOIN tbl_voucher_master v ON v.voucher_id = w.voucher_id
         WHERE w.company_id = p_company AND w.ledger_id = v_ledger
           AND v.voucher_status = 'POSTED'
           AND w.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR w.bcode = p_bcode)
    ),
    book_rows AS (
        SELECT 0 AS row_order, NULL::BIGINT AS tran_id, p_from AS tran_date,
              'OPENING'::TEXT AS voucher_no, o.ledger_id, o.ledger_name,
              abs(o.opening_net) AS amount,
              CASE WHEN o.opening_net < 0 THEN 'Cr' ELSE 'Dr' END::TEXT AS dr_cr,
              0::NUMERIC AS net_change, 'Opening balance'::TEXT AS narration,
              o.opening_net
          FROM bank_opening o
        UNION ALL
        SELECT 1, e.tran_id, e.tran_date, e.voucher_no, e.ledger_id, o.ledger_name,
              e.amount, e.dr_cr, e.net_change, e.narration, o.opening_net
          FROM entries e
          CROSS JOIN bank_opening o
    )
    SELECT e.tran_date, e.voucher_no, e.ledger_id, e.ledger_name::TEXT,
           CASE WHEN e.dr_cr = 'Dr' THEN e.amount ELSE 0 END,
           CASE WHEN e.dr_cr = 'Cr' THEN e.amount ELSE 0 END,
           e.opening_net + SUM(e.net_change) OVER (
              ORDER BY e.tran_date, e.row_order, e.tran_id),
           e.narration
      FROM book_rows e
     ORDER BY e.tran_date, e.row_order, e.tran_id;
END $$;

CREATE OR REPLACE FUNCTION fn_rpt_sale_register(
    p_company INT, p_from DATE, p_to DATE, p_party_id INT DEFAULT NULL,
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    sr_voucher_id BIGINT,
    sr_voucher_no TEXT,
    sr_voucher_date DATE,
    sr_customer_id INT,
    sr_customer_name TEXT,
    sr_taxable_amount NUMERIC,
    sr_cgst_amount NUMERIC,
    sr_sgst_amount NUMERIC,
    sr_igst_amount NUMERIC,
    sr_round_off_amount NUMERIC,
    sr_transaction_amount NUMERIC,
    sr_status TEXT)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 OR p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A company and valid sale-register date range are required';
    END IF;
    RETURN QUERY
    SELECT v.voucher_id, v.voucher_no::TEXT, v.voucher_date, v.customer_id,
           c.customer_name::TEXT, v.taxable_amount, v.cgst_amount, v.sgst_amount,
           v.igst_amount, v.round_off_amount::NUMERIC, v.transaction_amount,
           v.voucher_status::TEXT
      FROM tbl_voucher_master v
      JOIN tbl_customer_master c
        ON c.customer_id = v.customer_id AND c.company_id = v.company_id
     WHERE v.company_id = p_company AND v.voucher_type = 'SALE'
       AND v.voucher_status = 'POSTED'
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_party_id IS NULL OR v.customer_id = p_party_id)
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     ORDER BY v.voucher_date, v.voucher_id;
END $$;

CREATE OR REPLACE FUNCTION fn_rpt_sales_daily(
    p_company INT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    sd_date DATE,
    sd_bill_count BIGINT,
    sd_taxable_amount NUMERIC,
    sd_tax_amount NUMERIC,
    sd_round_off_amount NUMERIC,
    sd_total_amount NUMERIC)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 OR p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A company and valid daily-sales date range are required';
    END IF;
    RETURN QUERY
    SELECT v.voucher_date, count(*)::BIGINT, sum(v.taxable_amount),
           sum(v.cgst_amount + v.sgst_amount + v.igst_amount),
           sum(v.round_off_amount)::NUMERIC, sum(v.transaction_amount)
      FROM tbl_voucher_master v
     WHERE v.company_id = p_company AND v.voucher_type = 'SALE'
       AND v.voucher_status = 'POSTED'
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     GROUP BY v.voucher_date
     ORDER BY v.voucher_date;
END $$;

CREATE OR REPLACE FUNCTION fn_rpt_partner_investment(
    p_company INT, p_from DATE, p_to DATE, p_partner_id INT DEFAULT NULL,
    p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    pi_investment_id BIGINT,
    pi_date DATE,
    pi_partner_id INT,
    pi_partner_code TEXT,
    pi_partner_name TEXT,
    pi_voucher_no TEXT,
    pi_amount NUMERIC,
    pi_bank_account_id INT,
    pi_payment_mode_id INT,
    pi_remarks TEXT)
LANGUAGE plpgsql STABLE AS $$
BEGIN
    IF p_company IS NULL OR p_company <= 0 OR p_from IS NULL OR p_to IS NULL OR p_from > p_to THEN
        RAISE EXCEPTION 'A company and valid partner-investment date range are required';
    END IF;
    RETURN QUERY
    SELECT i.investment_id, i.investment_date, i.partner_id,
           p.partner_code::TEXT, p.partner_name::TEXT, v.voucher_no::TEXT,
           i.amount, i.bank_account_id, i.payment_mode_id, i.remarks::TEXT
      FROM tbl_partner_investment i
      JOIN tbl_partner_master p
        ON p.partner_id = i.partner_id AND p.company_id = i.company_id
      LEFT JOIN tbl_voucher_master v
        ON v.voucher_id = i.voucher_id AND v.company_id = i.company_id
     WHERE i.company_id = p_company
       AND i.investment_date BETWEEN p_from AND p_to
       AND (p_partner_id IS NULL OR i.partner_id = p_partner_id)
       AND (p_bcode IS NULL OR i.bcode = p_bcode)
     ORDER BY i.investment_date, i.investment_id;
END $$;
