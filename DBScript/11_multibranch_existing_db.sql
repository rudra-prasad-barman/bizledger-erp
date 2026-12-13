-- Repeatable branch-code migration for an existing V3 database.
-- Back up first. Apply after the existing-schema/table migrations and before
-- reinstalling 02_functions.sql and 03_procedures.sql.
BEGIN;

DROP PROCEDURE IF EXISTS public.usp_vendor_upsert(
    INT, INT, INT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT,
    TEXT, TEXT, TEXT, INT, TEXT, TEXT, DATE, BOOLEAN);

DO $$
BEGIN
    IF to_regclass('public.tbl_manu') IS NOT NULL THEN
        EXECUTE $delete$
            DELETE FROM public.tbl_manu
             WHERE menu_name = 'Vendor ICard Print' AND menu_upper_code = 50
        $delete$;
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS tbl_branch_master (
    branch_id   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id  INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode       VARCHAR(20),
    branch_name VARCHAR(120) NOT NULL,
    address     TEXT,
    phone       VARCHAR(30),
    is_active   BOOLEAN NOT NULL DEFAULT TRUE
);

ALTER TABLE tbl_branch_master
    ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);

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

INSERT INTO tbl_branch_master (company_id, branch_name, is_active)
SELECT company.company_id, 'Head Office', TRUE
  FROM tbl_company_profile company
 WHERE NOT EXISTS (
     SELECT 1 FROM tbl_branch_master branch
      WHERE branch.company_id = company.company_id
 );

UPDATE tbl_branch_master
   SET bcode = '001'
 WHERE bcode IS NULL
   AND branch_id = (
       SELECT head_office.branch_id
         FROM tbl_branch_master head_office
        WHERE head_office.company_id = tbl_branch_master.company_id
          AND UPPER(BTRIM(head_office.branch_name)) = 'HEAD OFFICE'
        ORDER BY head_office.branch_id
        LIMIT 1
   )
   AND NOT EXISTS (
       SELECT 1 FROM tbl_branch_master existing
        WHERE existing.company_id = tbl_branch_master.company_id
          AND existing.bcode = '001'
   );

WITH numbered_branches AS (
    SELECT branch_id, company_id,
           COALESCE((
               SELECT MAX(CASE WHEN current_branch.bcode ~ '^[0-9]+$'
                               THEN current_branch.bcode::BIGINT END)
                 FROM tbl_branch_master current_branch
                WHERE current_branch.company_id = branch.company_id
           ), 0)
           + ROW_NUMBER() OVER (
               PARTITION BY company_id
               ORDER BY branch_id) AS sequence_no
      FROM tbl_branch_master branch
     WHERE bcode IS NULL
)
UPDATE tbl_branch_master branch
   SET bcode = LPAD(numbered_branches.sequence_no::TEXT,
                    GREATEST(3, LENGTH(numbered_branches.sequence_no::TEXT)), '0')
  FROM numbered_branches
 WHERE branch.branch_id = numbered_branches.branch_id
   AND branch.company_id = numbered_branches.company_id;

ALTER TABLE tbl_branch_master
    ALTER COLUMN bcode SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_branch_master'::regclass
           AND conname = 'uq_branch_company_bcode'
    ) THEN
        ALTER TABLE tbl_branch_master
            ADD CONSTRAINT uq_branch_company_bcode UNIQUE (company_id, bcode);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_branch_master'::regclass
           AND conname = 'uq_branch_company_id'
    ) THEN
        ALTER TABLE tbl_branch_master
            ADD CONSTRAINT uq_branch_company_id UNIQUE (company_id, branch_id);
    END IF;
END $$;

DO $$
DECLARE
    branch_table TEXT;
BEGIN
    FOR branch_table IN
        SELECT unnest(ARRAY[
            'acc_ledger', 'acc_company_bank', 'wacc_tran', 'tbl_voucher_master',
            'tbl_stock_entry', 'tbl_stock_tran', 'tbl_company_jar_stock',
            'tbl_partner_investment', 'tbl_employee_salary', 'tbl_attendance_punch',
            'tbl_attendance_daily', 'tbl_salary_slip', 'tbl_salary_payment',
            'tbl_vehicle_trip', 'tbl_vehicle_expense', 'tbl_emipartpayment_master',
            'tbl_bank_reconciliation'
        ])
    LOOP
        IF to_regclass(format('public.%I', branch_table)) IS NOT NULL THEN
            EXECUTE format(
                'ALTER TABLE %I ADD COLUMN IF NOT EXISTS bcode VARCHAR(20)',
                branch_table);
        END IF;
    END LOOP;
END $$;

DO $$
DECLARE
    branch_table TEXT;
BEGIN
    FOR branch_table IN
        SELECT unnest(ARRAY[
            'acc_ledger', 'acc_company_bank', 'wacc_tran', 'tbl_voucher_master',
            'tbl_stock_entry', 'tbl_stock_tran', 'tbl_company_jar_stock',
            'tbl_partner_investment', 'tbl_employee_salary', 'tbl_attendance_punch',
            'tbl_attendance_daily', 'tbl_salary_slip', 'tbl_salary_payment',
            'tbl_vehicle_trip', 'tbl_vehicle_expense', 'tbl_emipartpayment_master',
            'tbl_bank_reconciliation'
        ])
    LOOP
        IF to_regclass(format('public.%I', branch_table)) IS NOT NULL THEN
            EXECUTE format(
                'UPDATE %I AS target
                    SET bcode = branch.bcode
                   FROM tbl_branch_master AS branch
                  WHERE target.company_id = branch.company_id
                    AND branch.branch_id = (
                        SELECT default_branch.branch_id
                          FROM tbl_branch_master AS default_branch
                         WHERE default_branch.company_id = target.company_id
                         ORDER BY CASE
                                      WHEN UPPER(BTRIM(default_branch.branch_name)) = ''HEAD OFFICE''
                                      THEN 0 ELSE 1
                                  END,
                                  default_branch.branch_id
                         LIMIT 1
                    )
                    AND target.bcode IS NULL',
                branch_table);
        END IF;
    END LOOP;
END $$;

DO $$
BEGIN
    IF to_regclass('public.wacc_tran') IS NOT NULL
       AND to_regclass('public.tbl_voucher_master') IS NOT NULL THEN
        UPDATE wacc_tran ledger_tran
           SET bcode = voucher.bcode
          FROM tbl_voucher_master voucher
         WHERE voucher.company_id = ledger_tran.company_id
            AND voucher.voucher_id = ledger_tran.voucher_id
            AND ledger_tran.bcode IS DISTINCT FROM voucher.bcode;
    END IF;

    IF to_regclass('public.tbl_stock_tran') IS NOT NULL
       AND to_regclass('public.tbl_stock_entry_line') IS NOT NULL
       AND to_regclass('public.tbl_stock_entry') IS NOT NULL
       AND EXISTS (
           SELECT 1 FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'tbl_stock_tran'
              AND column_name = 'stock_entry_line_id'
       ) THEN
        UPDATE tbl_stock_tran stock
           SET bcode = entry.bcode
          FROM tbl_stock_entry_line line
          JOIN tbl_stock_entry entry
            ON entry.company_id = line.company_id
           AND entry.stock_entry_id = line.stock_entry_id
         WHERE stock.company_id = entry.company_id
           AND stock.stock_entry_line_id = line.line_id
           AND stock.bcode IS DISTINCT FROM entry.bcode;
    END IF;

    IF to_regclass('public.tbl_partner_investment') IS NOT NULL
       AND to_regclass('public.tbl_voucher_master') IS NOT NULL THEN
        UPDATE tbl_partner_investment investment
           SET bcode = voucher.bcode
          FROM tbl_voucher_master voucher
         WHERE voucher.company_id = investment.company_id
            AND voucher.voucher_id = investment.voucher_id
            AND investment.bcode IS DISTINCT FROM voucher.bcode;
    END IF;

    IF to_regclass('public.tbl_salary_payment') IS NOT NULL
       AND to_regclass('public.tbl_salary_slip') IS NOT NULL THEN
        UPDATE tbl_salary_payment payment
           SET bcode = slip.bcode
          FROM tbl_salary_slip slip
          WHERE slip.company_id = payment.company_id
            AND slip.slip_id = payment.slip_id
            AND payment.bcode IS DISTINCT FROM slip.bcode;
    END IF;
END $$;

SET CONSTRAINTS ALL IMMEDIATE;

DO $$
DECLARE branch_table TEXT;
BEGIN
    FOR branch_table IN
        SELECT unnest(ARRAY[
            'acc_ledger', 'acc_company_bank', 'wacc_tran', 'tbl_voucher_master',
            'tbl_stock_entry', 'tbl_stock_tran', 'tbl_company_jar_stock',
            'tbl_partner_investment', 'tbl_employee_salary', 'tbl_attendance_punch',
            'tbl_attendance_daily', 'tbl_salary_slip', 'tbl_salary_payment',
            'tbl_vehicle_trip', 'tbl_vehicle_expense', 'tbl_emipartpayment_master',
            'tbl_bank_reconciliation'
        ])
    LOOP
        IF to_regclass(format('public.%I', branch_table)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE %I ALTER COLUMN bcode SET NOT NULL', branch_table);
            EXECUTE format(
                'CREATE INDEX IF NOT EXISTS %I ON %I (company_id, bcode)',
                'ix_' || branch_table || '_company_bcode', branch_table);
        END IF;
    END LOOP;
END $$;

DO $$
DECLARE
    branch_table TEXT;
    constraint_name TEXT;
BEGIN
    FOR branch_table, constraint_name IN
        SELECT * FROM (VALUES
            ('acc_ledger', 'fk_ledger_branch_company'),
            ('acc_company_bank', 'fk_company_bank_branch_company'),
            ('wacc_tran', 'fk_wacc_branch_company'),
            ('tbl_voucher_master', 'fk_voucher_branch_company'),
            ('tbl_stock_entry', 'fk_stock_entry_branch_company'),
            ('tbl_stock_tran', 'fk_stock_tran_branch_company'),
            ('tbl_company_jar_stock', 'fk_jar_stock_branch_company'),
            ('tbl_partner_investment', 'fk_partner_investment_branch_company'),
            ('tbl_employee_salary', 'fk_employee_salary_branch_company'),
            ('tbl_attendance_punch', 'fk_attendance_punch_branch_company'),
            ('tbl_attendance_daily', 'fk_attendance_daily_branch_company'),
            ('tbl_salary_slip', 'fk_salary_slip_branch_company'),
            ('tbl_salary_payment', 'fk_salary_payment_branch_company'),
            ('tbl_vehicle_trip', 'fk_vehicle_trip_branch_company'),
            ('tbl_vehicle_expense', 'fk_vehicle_expense_branch_company'),
            ('tbl_emipartpayment_master', 'fk_emi_payment_branch_company'),
            ('tbl_bank_reconciliation', 'fk_bank_reconciliation_branch_company')
        ) AS branch_objects(table_name, constraint_name)
    LOOP
        IF to_regclass(format('public.%I', branch_table)) IS NOT NULL
           AND NOT EXISTS (
               SELECT 1 FROM pg_constraint
                WHERE conrelid = to_regclass(format('public.%I', branch_table))
                  AND conname = constraint_name
           ) THEN
            EXECUTE format(
                'ALTER TABLE %I ADD CONSTRAINT %I
                 FOREIGN KEY (company_id, bcode)
                 REFERENCES tbl_branch_master(company_id, bcode)',
                branch_table, constraint_name);
        END IF;
    END LOOP;
END $$;

COMMIT;
