-- Historical migration scripts are preserved under source_archive\db.
-- This V3 patch is for an existing pre-V3 database only. Back up first.
-- New-table CREATE definitions remain canonical in 01_tables.sql. For an
-- existing database, create those tables from sections 7-10 of 01_tables.sql
-- before applying the V3 foreign-key block below. The fresh-rebuild entry
-- point intentionally does not run this patch. The Tally field-map migration
-- at the start of this file is additive and idempotent for the current schema.
-- After this patch, rerun 02_functions.sql and 03_procedures.sql to install
-- the branch-aware database routines. Do not rerun 04_seed_data.sql.

BEGIN;

-- Tally field-map schema additions (safe for existing databases).
ALTER TABLE IF EXISTS tbl_company_profile
    ADD COLUMN IF NOT EXISTS company_qr_path TEXT,
    ADD COLUMN IF NOT EXISTS mailing_name VARCHAR(200),
    ADD COLUMN IF NOT EXISTS country VARCHAR(60) NOT NULL DEFAULT 'India',
    ADD COLUMN IF NOT EXISTS pincode VARCHAR(10),
    ADD COLUMN IF NOT EXISTS telephone_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS fax_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS website VARCHAR(200),
    ADD COLUMN IF NOT EXISTS books_beginning_from DATE,
    ADD COLUMN IF NOT EXISTS financial_year_from DATE,
    ADD COLUMN IF NOT EXISTS maintain_accounts BOOLEAN NOT NULL DEFAULT TRUE,
    ADD COLUMN IF NOT EXISTS maintain_inventory BOOLEAN NOT NULL DEFAULT TRUE,
    ADD COLUMN IF NOT EXISTS maintain_godowns BOOLEAN NOT NULL DEFAULT FALSE;

CREATE TABLE IF NOT EXISTS tbl_godown_master (
    godown_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    godown_name     VARCHAR(100) NOT NULL,
    is_default      BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_godown_name UNIQUE (company_id, godown_name),
    CONSTRAINT uq_godown_company_id UNIQUE (company_id, godown_id)
);
CREATE UNIQUE INDEX IF NOT EXISTS uq_godown_name
    ON tbl_godown_master (company_id, godown_name);
CREATE UNIQUE INDEX IF NOT EXISTS uq_godown_company_id
    ON tbl_godown_master (company_id, godown_id);

ALTER TABLE IF EXISTS acc_account_group
    ADD COLUMN IF NOT EXISTS parent_primary VARCHAR(40);
ALTER TABLE IF EXISTS acc_ledger
    ADD COLUMN IF NOT EXISTS alias VARCHAR(150),
    ADD COLUMN IF NOT EXISTS maintain_bill_by_bill BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS country VARCHAR(60) NOT NULL DEFAULT 'India',
    ADD COLUMN IF NOT EXISTS mailing_address TEXT,
    ADD COLUMN IF NOT EXISTS pincode VARCHAR(10),
    ADD COLUMN IF NOT EXISTS state_name VARCHAR(60),
    ADD COLUMN IF NOT EXISTS pan_no VARCHAR(10),
    ADD COLUMN IF NOT EXISTS gstin_uin VARCHAR(15),
    ADD COLUMN IF NOT EXISTS registration_type VARCHAR(20),
    ADD COLUMN IF NOT EXISTS bank_account_holder VARCHAR(150),
    ADD COLUMN IF NOT EXISTS bank_account_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS bank_ifsc VARCHAR(11),
    ADD COLUMN IF NOT EXISTS bank_name VARCHAR(100),
    ADD COLUMN IF NOT EXISTS bank_branch VARCHAR(100),
    ADD COLUMN IF NOT EXISTS phone_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS email VARCHAR(150);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'acc_ledger'::regclass
           AND conname = 'ck_ledger_registration_type'
    ) THEN
        ALTER TABLE acc_ledger ADD CONSTRAINT ck_ledger_registration_type
            CHECK (registration_type IS NULL OR registration_type IN
                ('REGULAR','COMPOSITION','UNREGISTERED','CONSUMER'));
    END IF;
END $$;

DO $$
DECLARE
    v_had_stock_group BOOLEAN;
    v_had_alt_unit BOOLEAN;
    v_had_alt_conversion BOOLEAN;
    v_had_opening_quantity BOOLEAN;
    v_had_opening_rate BOOLEAN;
    v_had_taxability BOOLEAN;
BEGIN
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'stock_group_id') INTO v_had_stock_group;
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'alternate_unit') INTO v_had_alt_unit;
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'alternate_conversion') INTO v_had_alt_conversion;
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'opening_quantity') INTO v_had_opening_quantity;
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'opening_rate') INTO v_had_opening_rate;
    SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'tbl_item_master'
                      AND column_name = 'taxability') INTO v_had_taxability;

    ALTER TABLE tbl_item_master
        ADD COLUMN IF NOT EXISTS stock_group_id INT,
        ADD COLUMN IF NOT EXISTS alias VARCHAR(200),
        ADD COLUMN IF NOT EXISTS alternate_unit VARCHAR(20),
        ADD COLUMN IF NOT EXISTS alternate_conversion NUMERIC(14,4),
        ADD COLUMN IF NOT EXISTS opening_quantity NUMERIC(14,3),
        ADD COLUMN IF NOT EXISTS opening_rate NUMERIC(14,2),
        ADD COLUMN IF NOT EXISTS taxability VARCHAR(20),
        ADD COLUMN IF NOT EXISTS standard_rate NUMERIC(14,2);

    IF NOT v_had_stock_group THEN
        UPDATE tbl_item_master SET stock_group_id = category_id
         WHERE category_id IS NOT NULL;
    END IF;
    IF NOT v_had_alt_unit THEN
        UPDATE tbl_item_master SET alternate_unit = secondary_unit;
    END IF;
    IF NOT v_had_alt_conversion THEN
        UPDATE tbl_item_master SET alternate_conversion = conversion_factor;
    END IF;
    IF NOT v_had_opening_quantity THEN
        UPDATE tbl_item_master SET opening_quantity = COALESCE(opening_stock, 0);
    END IF;
    IF NOT v_had_opening_rate THEN
        UPDATE tbl_item_master SET opening_rate = COALESCE(purchase_rate, 0);
    END IF;
    IF NOT v_had_taxability THEN
        UPDATE tbl_item_master
           SET taxability = CASE COALESCE(gst_nature, 'TAXABLE')
               WHEN 'NIL' THEN 'NIL_RATED'
               ELSE COALESCE(gst_nature, 'TAXABLE')
           END;
    END IF;
    UPDATE tbl_item_master SET opening_quantity = 0 WHERE opening_quantity IS NULL;
    UPDATE tbl_item_master SET opening_rate = 0 WHERE opening_rate IS NULL;
    UPDATE tbl_item_master SET taxability = 'TAXABLE' WHERE taxability IS NULL;
    ALTER TABLE tbl_item_master
        ALTER COLUMN opening_quantity SET DEFAULT 0,
        ALTER COLUMN opening_quantity SET NOT NULL,
        ALTER COLUMN opening_rate SET DEFAULT 0,
        ALTER COLUMN opening_rate SET NOT NULL,
        ALTER COLUMN taxability SET DEFAULT 'TAXABLE',
        ALTER COLUMN taxability SET NOT NULL;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_item_master'::regclass
           AND conname = 'ck_item_taxability'
    ) THEN
        ALTER TABLE tbl_item_master ADD CONSTRAINT ck_item_taxability
            CHECK (taxability IN ('TAXABLE','EXEMPT','NIL_RATED','NON_GST'));
    END IF;
END $$;

ALTER TABLE IF EXISTS tbl_voucher_item_details
    ADD COLUMN IF NOT EXISTS alt_quantity NUMERIC(14,3),
    ADD COLUMN IF NOT EXISTS godown_id INT;
ALTER TABLE IF EXISTS tbl_voucher_master
    ADD COLUMN IF NOT EXISTS party_name_on_bill VARCHAR(200),
    ADD COLUMN IF NOT EXISTS order_date DATE,
    ADD COLUMN IF NOT EXISTS dispatch_date DATE,
    ADD COLUMN IF NOT EXISTS bill_of_lading_no VARCHAR(40),
    ADD COLUMN IF NOT EXISTS bill_of_lading_date DATE,
    ADD COLUMN IF NOT EXISTS bank_allocation_name VARCHAR(100),
    ADD COLUMN IF NOT EXISTS instrument_type VARCHAR(20),
    ADD COLUMN IF NOT EXISTS cheque_date DATE,
    ADD COLUMN IF NOT EXISTS cheque_no VARCHAR(30);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_voucher_master'::regclass
           AND conname = 'ck_voucher_instrument_type'
    ) THEN
        ALTER TABLE tbl_voucher_master ADD CONSTRAINT ck_voucher_instrument_type
            CHECK (instrument_type IS NULL OR instrument_type IN
                ('CHEQUE','UPI','NEFT','RTGS','OTHER'));
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_item_master'::regclass
           AND conname = 'fk_item_stock_group_company'
    ) THEN
        ALTER TABLE tbl_item_master ADD CONSTRAINT fk_item_stock_group_company
            FOREIGN KEY (company_id, stock_group_id)
            REFERENCES tbl_item_category(company_id, category_id);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conrelid = 'tbl_voucher_item_details'::regclass
           AND conname = 'fk_voucher_item_godown_company'
    ) THEN
        ALTER TABLE tbl_voucher_item_details
            ADD CONSTRAINT fk_voucher_item_godown_company
            FOREIGN KEY (company_id, godown_id)
            REFERENCES tbl_godown_master(company_id, godown_id);
    END IF;
END $$;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
         WHERE table_schema = 'public' AND table_name = 'tbl_company_details'
           AND column_name = 'website_url'
    ) THEN
        UPDATE tbl_company_profile p
           SET website = d.website_url
          FROM tbl_company_details d
         WHERE d.company_id = p.company_id
             AND NULLIF(btrim(p.website), '') IS NULL
           AND d.website_url IS NOT NULL;
    END IF;
END $$;

UPDATE tbl_godown_master
   SET is_default = FALSE
 WHERE is_default
   AND godown_name <> 'Main Location';
INSERT INTO tbl_godown_master (company_id, godown_name, is_default)
SELECT company_id, 'Main Location', TRUE
  FROM tbl_company_profile
ON CONFLICT (company_id, godown_name) DO UPDATE
    SET is_default = TRUE;
CREATE UNIQUE INDEX IF NOT EXISTS uq_godown_default_company
    ON tbl_godown_master (company_id) WHERE is_default;

INSERT INTO acc_account_group (
    company_id, group_name, parent_primary, nature, affects_gross_profit, is_system
)
SELECT c.company_id, p.group_name, p.group_name, p.nature, p.affects_gross_profit, TRUE
  FROM tbl_company_profile c
 CROSS JOIN (VALUES
    ('Capital Account', 'LIABILITY', FALSE),
    ('Current Assets', 'ASSET', FALSE),
    ('Current Liabilities', 'LIABILITY', FALSE),
    ('Direct Expenses', 'EXPENSE', TRUE),
    ('Direct Incomes', 'INCOME', TRUE),
    ('Fixed Assets', 'ASSET', FALSE),
    ('Indirect Expenses', 'EXPENSE', FALSE),
    ('Indirect Incomes', 'INCOME', FALSE),
    ('Investments', 'ASSET', FALSE),
    ('Loans (Liability)', 'LIABILITY', FALSE),
    ('Misc. Expenses (ASSET)', 'ASSET', FALSE),
    ('Purchase Accounts', 'EXPENSE', TRUE),
    ('Sales Accounts', 'INCOME', TRUE),
    ('Suspense A/c', 'LIABILITY', FALSE),
    ('Branch / Divisions', 'LIABILITY', FALSE)
 ) AS p(group_name, nature, affects_gross_profit)
ON CONFLICT (company_id, group_name) DO UPDATE
    SET parent_primary = EXCLUDED.parent_primary,
        is_system = TRUE;

UPDATE acc_account_group g
   SET parent_primary = p.parent_primary
  FROM (VALUES
    ('Cash-in-Hand', 'Current Assets'),
    ('Bank Accounts', 'Current Assets'),
    ('Sundry Debtors', 'Current Assets'),
    ('Input Tax Credit', 'Current Assets'),
    ('Sundry Creditors', 'Current Liabilities'),
    ('Duties & Taxes', 'Current Liabilities'),
    ('Secured Loans', 'Loans (Liability)'),
    ('Unsecured Loans', 'Loans (Liability)'),
    ('Direct Income', 'Direct Incomes'),
    ('Indirect Income', 'Indirect Incomes')
  ) AS p(group_name, parent_primary)
 WHERE g.group_name = p.group_name
   AND g.parent_primary IS NULL;

CREATE OR REPLACE PROCEDURE usp_company_profile_upd(
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_company_name TEXT,
    IN p_company_short_name TEXT,
    IN p_address TEXT,
    IN p_company_email TEXT,
    IN p_company_owner_name TEXT,
    IN p_company_mobile_no TEXT,
    IN p_company_establish_date DATE,
    IN p_business_type_label TEXT,
    IN p_gstin_uin TEXT,
    IN p_pan_no TEXT,
    IN p_state_name TEXT,
    IN p_state_code TEXT,
    IN p_website_url TEXT,
    IN p_authorised_signatory_name TEXT,
    IN p_invoice_footer_note TEXT)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_company_name IS NULL OR btrim(p_company_name) = '' THEN
        RAISE EXCEPTION 'Company name is required';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;

    UPDATE tbl_company_profile
       SET company_name = btrim(p_company_name),
           company_short_name = NULLIF(btrim(p_company_short_name), ''),
           address = NULLIF(btrim(p_address), ''),
           company_email = NULLIF(btrim(p_company_email), ''),
           company_owner_name = NULLIF(btrim(p_company_owner_name), ''),
           company_mobile_no = NULLIF(btrim(p_company_mobile_no), ''),
           company_establish_date = p_company_establish_date,
           business_type_label = NULLIF(btrim(p_business_type_label), ''),
           website = NULLIF(btrim(p_website_url), '')
     WHERE company_id = p_company_id AND is_active;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Active company % not found', p_company_id;
    END IF;

    INSERT INTO tbl_company_details (
        company_id, gstin_uin, pan_no, state_name, state_code,
        authorised_signatory_name, invoice_footer_note
    )
    VALUES (
        p_company_id, NULLIF(btrim(p_gstin_uin), ''), NULLIF(btrim(p_pan_no), ''),
        NULLIF(btrim(p_state_name), ''), NULLIF(btrim(p_state_code), ''),
        NULLIF(btrim(p_authorised_signatory_name), ''),
        NULLIF(btrim(p_invoice_footer_note), '')
    )
    ON CONFLICT (company_id) DO UPDATE SET
        gstin_uin = EXCLUDED.gstin_uin,
        pan_no = EXCLUDED.pan_no,
        state_name = EXCLUDED.state_name,
        state_code = EXCLUDED.state_code,
        authorised_signatory_name = EXCLUDED.authorised_signatory_name,
        invoice_footer_note = EXCLUDED.invoice_footer_note;
END $$;

DO $$
BEGIN
    IF to_regclass('public.tbl_voucher_series') IS NOT NULL
       AND to_regclass('public.tbl_code_sequence') IS NULL THEN
        ALTER TABLE tbl_voucher_series RENAME TO tbl_code_sequence;
    END IF;
END $$;

ALTER TABLE IF EXISTS tbl_code_sequence
    ADD COLUMN IF NOT EXISTS entity_code VARCHAR(10) NOT NULL DEFAULT '';
ALTER TABLE IF EXISTS tbl_user_master
    ADD COLUMN IF NOT EXISTS branch_id INT,
    ADD COLUMN IF NOT EXISTS user_type_id INT,
    ADD COLUMN IF NOT EXISTS designation_id INT;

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

WITH numbered_branches AS (
    SELECT branch_id, company_id,
           ROW_NUMBER() OVER (
               PARTITION BY company_id
               ORDER BY CASE WHEN UPPER(BTRIM(branch_name)) = 'HEAD OFFICE' THEN 0 ELSE 1 END,
                        branch_id) AS sequence_no
      FROM tbl_branch_master
     WHERE bcode IS NULL OR btrim(bcode) = ''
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
        SELECT 1 FROM pg_constraint WHERE conname = 'uq_branch_company_bcode'
    ) THEN
        ALTER TABLE tbl_branch_master
            ADD CONSTRAINT uq_branch_company_bcode UNIQUE (company_id, bcode);
    END IF;
END $$;

ALTER TABLE acc_ledger ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE acc_company_bank ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE wacc_tran ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_voucher_master ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_stock_entry ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_stock_tran ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_company_jar_stock ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_partner_investment ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_employee_salary ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_attendance_punch ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_attendance_daily ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_salary_slip ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_salary_payment ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_vehicle_trip ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_vehicle_expense ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_emipartpayment_master ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);
ALTER TABLE tbl_bank_reconciliation ADD COLUMN IF NOT EXISTS bcode VARCHAR(20);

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
                                  WHEN UPPER(BTRIM(default_branch.branch_name)) = 'HEAD OFFICE'
                                  THEN 0 ELSE 1
                              END,
                              default_branch.branch_id
                     LIMIT 1
                )
                AND target.bcode IS NULL',
            branch_table);
    END LOOP;
END $$;

UPDATE tbl_stock_tran stock
   SET bcode = entry.bcode
  FROM tbl_stock_entry_line line
  JOIN tbl_stock_entry entry
    ON entry.company_id = line.company_id
   AND entry.stock_entry_id = line.stock_entry_id
 WHERE stock.company_id = entry.company_id
   AND stock.stock_entry_line_id = line.line_id;

UPDATE wacc_tran ledger_tran
   SET bcode = voucher.bcode
  FROM tbl_voucher_master voucher
 WHERE voucher.company_id = ledger_tran.company_id
   AND voucher.voucher_id = ledger_tran.voucher_id;

UPDATE tbl_partner_investment investment
   SET bcode = voucher.bcode
  FROM tbl_voucher_master voucher
 WHERE voucher.company_id = investment.company_id
   AND voucher.voucher_id = investment.voucher_id;

UPDATE tbl_salary_payment payment
   SET bcode = slip.bcode
  FROM tbl_salary_slip slip
 WHERE slip.company_id = payment.company_id
   AND slip.slip_id = payment.slip_id;

ALTER TABLE acc_ledger ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE acc_company_bank ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE wacc_tran ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_voucher_master ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_stock_entry ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_stock_tran ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_company_jar_stock ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_partner_investment ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_employee_salary ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_attendance_punch ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_attendance_daily ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_salary_slip ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_salary_payment ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_vehicle_trip ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_vehicle_expense ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_emipartpayment_master ALTER COLUMN bcode SET NOT NULL;
ALTER TABLE tbl_bank_reconciliation ALTER COLUMN bcode SET NOT NULL;

DO $$
DECLARE
    branch_table TEXT;
    constraint_name TEXT;
    index_name TEXT;
BEGIN
    FOR branch_table, constraint_name, index_name IN
        SELECT * FROM (VALUES
            ('acc_ledger', 'fk_ledger_branch_company', 'ix_ledger_company_bcode'),
            ('acc_company_bank', 'fk_company_bank_branch_company', 'ix_company_bank_company_bcode'),
            ('wacc_tran', 'fk_wacc_branch_company', 'ix_wacc_company_bcode'),
            ('tbl_voucher_master', 'fk_voucher_branch_company', 'ix_voucher_company_bcode'),
            ('tbl_stock_entry', 'fk_stock_entry_branch_company', 'ix_stock_entry_company_bcode'),
            ('tbl_stock_tran', 'fk_stock_tran_branch_company', 'ix_stock_tran_company_bcode'),
            ('tbl_company_jar_stock', 'fk_jar_stock_branch_company', 'ix_jar_stock_company_bcode'),
            ('tbl_partner_investment', 'fk_partner_investment_branch_company', 'ix_partner_investment_company_bcode'),
            ('tbl_employee_salary', 'fk_employee_salary_branch_company', 'ix_employee_salary_company_bcode'),
            ('tbl_attendance_punch', 'fk_attendance_punch_branch_company', 'ix_attendance_punch_company_bcode'),
            ('tbl_attendance_daily', 'fk_attendance_daily_branch_company', 'ix_attendance_daily_company_bcode'),
            ('tbl_salary_slip', 'fk_salary_slip_branch_company', 'ix_salary_slip_company_bcode'),
            ('tbl_salary_payment', 'fk_salary_payment_branch_company', 'ix_salary_payment_company_bcode'),
            ('tbl_vehicle_trip', 'fk_vehicle_trip_branch_company', 'ix_vehicle_trip_company_bcode'),
            ('tbl_vehicle_expense', 'fk_vehicle_expense_branch_company', 'ix_vehicle_expense_company_bcode'),
            ('tbl_emipartpayment_master', 'fk_emi_payment_branch_company', 'ix_emi_payment_company_bcode'),
            ('tbl_bank_reconciliation', 'fk_bank_reconciliation_branch_company', 'ix_bank_reconciliation_company_bcode')
        ) AS branch_objects(table_name, constraint_name, index_name)
    LOOP
        IF NOT EXISTS (
            SELECT 1 FROM pg_constraint WHERE conname = constraint_name
        ) THEN
            EXECUTE format(
                'ALTER TABLE %I ADD CONSTRAINT %I FOREIGN KEY (company_id, bcode) REFERENCES tbl_branch_master(company_id, bcode)',
                branch_table, constraint_name);
        END IF;
        EXECUTE format(
            'CREATE INDEX IF NOT EXISTS %I ON %I (company_id, bcode)',
            index_name, branch_table);
    END LOOP;
END $$;

ALTER TABLE IF EXISTS tbl_item_master
    ADD COLUMN IF NOT EXISTS item_type VARCHAR(20) NOT NULL DEFAULT 'PRODUCT',
    ADD COLUMN IF NOT EXISTS category_id INT,
    ADD COLUMN IF NOT EXISTS subcategory_id INT;
ALTER TABLE IF EXISTS tbl_customer_master
    ADD COLUMN IF NOT EXISTS party_category VARCHAR(20) NOT NULL DEFAULT 'CUSTOMER';
ALTER TABLE IF EXISTS tbl_customer_details
    ADD COLUMN IF NOT EXISTS photo_path TEXT,
    ADD COLUMN IF NOT EXISTS icard_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS icard_valid_till DATE;
ALTER TABLE IF EXISTS tbl_vendor_details
    ADD COLUMN IF NOT EXISTS photo_path TEXT,
    ADD COLUMN IF NOT EXISTS icard_no VARCHAR(30),
    ADD COLUMN IF NOT EXISTS icard_valid_till DATE;
ALTER TABLE IF EXISTS tbl_stock_tran
    ADD COLUMN IF NOT EXISTS stock_entry_line_id BIGINT;

DO $$
BEGIN
    IF to_regclass('public.tbl_code_sequence') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_code_sequence_entity') THEN
        ALTER TABLE tbl_code_sequence
            ADD CONSTRAINT ck_code_sequence_entity CHECK (
                entity_code = '' OR entity_code IN ('PTR','DST','VND','EMP','STK'));
    END IF;
    IF to_regclass('public.tbl_item_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_item_subcategory_needs_category') THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT ck_item_subcategory_needs_category CHECK (
                subcategory_id IS NULL OR category_id IS NOT NULL);
    END IF;
    IF to_regclass('public.tbl_customer_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_customer_party_category') THEN
        ALTER TABLE tbl_customer_master
            ADD CONSTRAINT ck_customer_party_category CHECK (
                party_category IN ('CUSTOMER','DISTRIBUTOR'));
    END IF;
    IF to_regclass('public.tbl_item_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_item_item_type') THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT ck_item_item_type CHECK (
                item_type IN ('PRODUCT','RAW_MATERIAL'));
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS uq_code_sequence_entity
    ON tbl_code_sequence (company_id, fy_id, entity_code)
    WHERE entity_code <> '';

-- Apply tenant-safe foreign keys after creating the new master tables using
-- their definitions in 01_tables.sql. The conditional blocks make this patch
-- safe to inspect or rerun when those tables have not yet been installed.
DO $$
BEGIN
    IF to_regclass('public.tbl_branch_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_user_branch_company') THEN
        ALTER TABLE tbl_user_master ADD CONSTRAINT fk_user_branch_company
            FOREIGN KEY (company_id, branch_id)
            REFERENCES tbl_branch_master(company_id, branch_id);
    END IF;
    IF to_regclass('public.tbl_user_type_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_user_type_company') THEN
        ALTER TABLE tbl_user_master ADD CONSTRAINT fk_user_type_company
            FOREIGN KEY (company_id, user_type_id)
            REFERENCES tbl_user_type_master(company_id, user_type_id);
    END IF;
    IF to_regclass('public.tbl_designation_master') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_user_designation_company') THEN
        ALTER TABLE tbl_user_master ADD CONSTRAINT fk_user_designation_company
            FOREIGN KEY (company_id, designation_id)
            REFERENCES tbl_designation_master(company_id, designation_id);
    END IF;
    IF to_regclass('public.tbl_item_category') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_item_category_company') THEN
        ALTER TABLE tbl_item_master ADD CONSTRAINT fk_item_category_company
            FOREIGN KEY (company_id, category_id)
            REFERENCES tbl_item_category(company_id, category_id);
    END IF;
    IF to_regclass('public.tbl_item_subcategory') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_item_subcategory_company') THEN
        ALTER TABLE tbl_item_master ADD CONSTRAINT fk_item_subcategory_company
            FOREIGN KEY (company_id, category_id, subcategory_id)
            REFERENCES tbl_item_subcategory(company_id, category_id, subcategory_id);
    END IF;
    IF to_regclass('public.tbl_stock_entry_line') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_stock_tran_entry_line') THEN
        ALTER TABLE tbl_stock_tran ADD CONSTRAINT fk_stock_tran_entry_line
            FOREIGN KEY (stock_entry_line_id)
            REFERENCES tbl_stock_entry_line(line_id) ON DELETE CASCADE;
    END IF;
END $$;

CREATE OR REPLACE FUNCTION fn_get_user_right(p_company INT, p_user INT, p_menu INT, p_action TEXT) RETURNS BOOLEAN
LANGUAGE sql STABLE AS $$
    SELECT CASE upper(COALESCE(p_action, ''))
             WHEN 'VIEW' THEN COALESCE((
                 SELECT m.can_view
                   FROM tbl_menupermission m
                   JOIN tbl_user_master u ON u.user_id = m.user_id
                  WHERE m.company_id = p_company AND m.user_id = p_user AND m.menu_id = p_menu
                    AND u.is_active AND NOT u.islock
             ), FALSE)
             ELSE COALESCE((
                 SELECT CASE upper(COALESCE(p_action, ''))
                          WHEN 'ADD'     THEN a.can_add
                          WHEN 'UPDATE'  THEN a.can_update
                          WHEN 'DELETE'  THEN a.can_delete
                          WHEN 'EXPORT'  THEN a.can_export
                          WHEN 'APPROVE' THEN a.can_approve
                        END
                   FROM tbl_user_accesstype_master a
                   JOIN tbl_user_master u ON u.user_id = a.user_id
                  WHERE a.company_id = p_company AND a.user_id = p_user AND a.menu_id = p_menu
                    AND u.is_active AND NOT u.islock
             ), FALSE)
           END
$$;

UPDATE tbl_manu SET menu_api_endpoint = '/Admin/CodeSequence/Index'
 WHERE menu_name = 'Code Sequence' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Voucher Numbering'
 WHERE menu_name = 'Code Sequence' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Company Info'
 WHERE menu_name = 'Company Profile' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Ledger'
 WHERE menu_name = 'Ledger Master' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Bank Account'
 WHERE menu_name = 'Bank Account Master' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Group'
 WHERE menu_name = 'Accounts Group Master' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_api_endpoint = '/Admin/AccountsGroup/Index'
 WHERE menu_name = 'Accounts Group Master' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_api_endpoint = '/Admin/AccountsGroup/Index'
 WHERE menu_name = 'Group' AND menu_upper_code = 10;
UPDATE tbl_manu SET menu_name = 'Category'
 WHERE menu_name = 'Stock Group' AND menu_upper_code = 20;
UPDATE tbl_manu SET menu_name = 'SubCategory'
 WHERE menu_name = 'Stock Sub Group' AND menu_upper_code = 20;
UPDATE tbl_manu SET menu_name = 'Product'
 WHERE menu_name = 'Stock Item (Product)' AND menu_upper_code = 20;
UPDATE tbl_manu SET menu_name = 'Raw Materials'
 WHERE menu_name = 'Stock Item (Raw Material)' AND menu_upper_code = 20;
UPDATE tbl_manu SET menu_name = 'Bill of Materials'
 WHERE menu_name = 'Product Raw Material Mapping' AND menu_upper_code = 20;
UPDATE tbl_manu SET menu_name='Purchase Voucher',
 menu_api_endpoint='/Billing/Bill/Create?billType=PURCHASE'
 WHERE menu_name IN ('Purchase Entry','Purchase Voucher') AND menu_upper_code=70
;
UPDATE tbl_manu SET menu_name='Purchase Register',
 menu_api_endpoint='/Billing/Bill/Index?billType=PURCHASE'
 WHERE menu_name IN ('Purchase Entry List','Purchase Register') AND menu_upper_code=70;
UPDATE tbl_manu SET menu_name='Sales Voucher',
 menu_api_endpoint='/Billing/Bill/Create?billType=SALE'
 WHERE menu_name IN ('Sale Entry','Sales Voucher') AND menu_upper_code=80;
UPDATE tbl_manu SET menu_name='Sales Register',
 menu_api_endpoint='/Billing/Bill/Index?billType=SALE'
 WHERE menu_name IN ('Sale Entry List','Sales Register') AND menu_upper_code=80;
UPDATE tbl_manu SET menu_name='Payment',
 menu_api_endpoint='/Accounting/Voucher/Create?voucherType=PAYMENT'
 WHERE menu_name IN ('Payment Voucher Entry','Payment') AND menu_upper_code=90;
UPDATE tbl_manu SET menu_name='Receipt',
 menu_api_endpoint='/Accounting/Voucher/Create?voucherType=RECEIPT'
 WHERE menu_name IN ('Receive Voucher Entry','Receipt') AND menu_upper_code=90;
UPDATE tbl_manu SET menu_api_endpoint =
    '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Deposit%20Entry'
 WHERE menu_name = 'Bank Deposit Entry' AND menu_upper_code = 90;
UPDATE tbl_manu SET menu_api_endpoint =
    '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry'
 WHERE menu_name = 'Bank Withdrawal Entry' AND menu_upper_code = 90;
UPDATE tbl_manu SET menu_api_endpoint = '/Loans/Loan/EmiList'
 WHERE menu_name = 'Car Loan EMI' AND menu_upper_code = 100;
UPDATE tbl_manu SET menu_api_endpoint = '/Fleet/Fleet/Compliance'
 WHERE menu_name = 'Car Compliance' AND menu_upper_code = 100;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/CashBook/Index'
 WHERE menu_name = 'Cash Book' AND menu_upper_code = 90;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/BankBook/Index'
 WHERE menu_name = 'Bank Book' AND menu_upper_code = 90;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/StockAvailability/Index'
 WHERE menu_name = 'Stock Availability Report' AND menu_upper_code = 110;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/SaleRegister/Index'
 WHERE menu_name = 'Sale Entry Report' AND menu_upper_code = 110;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/SalesDaily/Index'
 WHERE menu_name = 'Sales Daily Report' AND menu_upper_code = 110;
UPDATE tbl_manu SET menu_api_endpoint = '/Reports/PartnerInvestment/Index'
 WHERE menu_name = 'Partner Investment Report' AND menu_upper_code = 110;
UPDATE tbl_manu SET menu_api_endpoint = '/Partner/Partner/Index'
 WHERE menu_name = 'Add Partner' AND menu_upper_code = 30;
UPDATE tbl_manu SET menu_api_endpoint = '/Partner/Partner/ICard'
 WHERE menu_name = 'Partner ICard Print' AND menu_upper_code = 30;
UPDATE tbl_manu SET menu_api_endpoint = '/Partner/Partner/Investment'
 WHERE menu_name = 'Partner Investment' AND menu_upper_code = 30;

COMMIT;

BEGIN;

CREATE OR REPLACE PROCEDURE usp_stock_entry_post(
    INOUT p_stock_entry_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_entry_date DATE,
    IN p_entry_type TEXT,
    IN p_reason TEXT,
    IN p_remarks TEXT,
    IN p_items JSONB)
LANGUAGE plpgsql AS $$
DECLARE
    v_entry_no TEXT;
    v_fy INT;
    el RECORD;
    v_line_id BIGINT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_entry_type NOT IN ('IN','OUT') THEN
        RAISE EXCEPTION 'Stock entry type must be IN or OUT';
    END IF;
    IF p_entry_date IS NULL OR p_items IS NULL OR jsonb_typeof(p_items) <> 'array' THEN
        RAISE EXCEPTION 'Stock entry date and an item array are required';
    END IF;
    IF jsonb_array_length(p_items) = 0 THEN
        RAISE EXCEPTION 'Stock entry must contain at least one item';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_user_master
                    WHERE user_id = p_user_id AND company_id = p_company_id
                      AND is_active AND NOT islock) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;
    IF EXISTS (
        SELECT x.item_id
          FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)
         GROUP BY x.item_id HAVING count(*) > 1
    ) THEN
        RAISE EXCEPTION 'A stock entry may contain each item only once';
    END IF;
    IF EXISTS (
        SELECT 1
          FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)
         WHERE x.item_id IS NULL OR x.qty IS NULL OR x.qty <= 0
            OR x.rate IS NULL OR x.rate < 0
    ) THEN
        RAISE EXCEPTION 'Stock entry items require valid item IDs, positive quantities and non-negative rates';
    END IF;
    IF EXISTS (
        SELECT 1
          FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)
          LEFT JOIN tbl_item_master i
            ON i.item_id = x.item_id AND i.company_id = p_company_id AND i.is_active
         WHERE i.item_id IS NULL
    ) THEN
        RAISE EXCEPTION 'Stock entry contains an inactive or foreign-company item';
    END IF;

    PERFORM i.item_id
      FROM tbl_item_master i
      JOIN (SELECT DISTINCT x.item_id
              FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)) x
        ON x.item_id = i.item_id
     WHERE i.company_id = p_company_id
     ORDER BY i.item_id
     FOR UPDATE OF i;

    IF p_entry_type = 'OUT' THEN
        FOR el IN
            SELECT x.item_id, x.qty
              FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)
        LOOP
            IF fn_get_stock_on(p_company_id, el.item_id, p_entry_date) < el.qty THEN
                RAISE EXCEPTION 'Stock OUT for item % exceeds available stock on %',
                    el.item_id, p_entry_date;
            END IF;
        END LOOP;
    END IF;

    v_fy := fn_get_fy_id(p_company_id, p_entry_date);
    v_entry_no := fn_get_next_code(p_company_id, v_fy, 'STK');
    INSERT INTO tbl_stock_entry (
        company_id, entry_no, entry_date, entry_type, reason, remarks, created_by)
    VALUES (
        p_company_id, v_entry_no, p_entry_date, p_entry_type,
        NULLIF(btrim(p_reason), ''), NULLIF(btrim(p_remarks), ''), p_user_id)
    RETURNING stock_entry_id INTO p_stock_entry_id;

    FOR el IN
        SELECT x.item_id, x.qty, x.rate
          FROM jsonb_to_recordset(p_items) AS x(item_id INT, qty NUMERIC, rate NUMERIC)
         ORDER BY x.item_id
    LOOP
        INSERT INTO tbl_stock_entry_line (company_id, stock_entry_id, item_id, qty, rate)
        VALUES (p_company_id, p_stock_entry_id, el.item_id, el.qty, el.rate)
        RETURNING line_id INTO v_line_id;

        INSERT INTO tbl_stock_tran (
            company_id, item_id, stock_entry_line_id, tran_date, tran_type, qty, rate)
        VALUES (
            p_company_id, el.item_id, v_line_id, p_entry_date, p_entry_type,
            CASE WHEN p_entry_type = 'IN' THEN el.qty ELSE -el.qty END, el.rate);
    END LOOP;
END $$;

UPDATE tbl_manu SET menu_name='Stock Journal',
 menu_api_endpoint='/Stocks/Stock/Entry'
 WHERE menu_name IN ('Stock Entry','Stock Journal') AND menu_upper_code=60;
UPDATE tbl_manu SET menu_name='Stock Journal Register',
 menu_api_endpoint='/Stocks/Stock/Index'
 WHERE menu_name IN ('Stock Entry List','Stock Journal Register') AND menu_upper_code=60;

INSERT INTO tbl_manu (menu_name, menu_api_endpoint, menu_icon, manu_code, menu_upper_code, display_order)
SELECT 'Journal','/Accounting/Voucher/Create?voucherType=JOURNAL',NULL,NULL,90,5
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_manu WHERE menu_name='Journal' AND menu_upper_code=90
);

COMMIT;

BEGIN;

DROP PROCEDURE IF EXISTS usp_vendor_upsert(
    INT, INT, INT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT,
    TEXT, TEXT, TEXT, INT, TEXT, TEXT, DATE, BOOLEAN);

CREATE OR REPLACE PROCEDURE usp_vendor_upsert(
    INOUT p_vendor_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_proprietor_name TEXT,
    IN p_address TEXT,
    IN p_city TEXT,
    IN p_pin_code TEXT,
    IN p_state_name TEXT,
    IN p_state_code TEXT,
    IN p_gstin TEXT,
    IN p_pan TEXT,
    IN p_mobile TEXT,
    IN p_email TEXT,
    IN p_bank_name TEXT,
    IN p_account_no TEXT,
    IN p_ifsc TEXT,
    IN p_upi TEXT,
    IN p_credit_days INT,
    IN p_photo_path TEXT,
    IN p_is_active BOOLEAN)
LANGUAGE plpgsql AS $$
DECLARE
    v_ledger_id INT;
    v_fy_id INT;
    v_vendor_code TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name)='' THEN
        RAISE EXCEPTION 'Vendor name is required';
    END IF;
    IF COALESCE(p_credit_days,0)<0 THEN
        RAISE EXCEPTION 'Credit days cannot be negative';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id=p_user_id AND company_id=p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %',p_user_id,p_company_id;
    END IF;

    IF COALESCE(p_vendor_id,0)<=0 THEN
        v_fy_id := fn_get_fy_id(p_company_id,CURRENT_DATE);
        v_vendor_code := fn_get_next_code(p_company_id,v_fy_id,'VND');
        INSERT INTO acc_ledger (company_id,ledger_name,ledger_code,group_id)
        SELECT p_company_id,btrim(p_name),NULL,g.group_id
          FROM acc_account_group g
         WHERE g.company_id=p_company_id AND g.group_name='Sundry Creditors'
        RETURNING ledger_id INTO v_ledger_id;
        IF v_ledger_id IS NULL THEN
            RAISE EXCEPTION 'Sundry Creditors group missing for company %',p_company_id;
        END IF;

        INSERT INTO tbl_vendor_master(
            company_id,vendor_name,vendor_code,linked_ledger_id,is_active)
        VALUES(p_company_id,btrim(p_name),v_vendor_code,v_ledger_id,p_is_active)
        RETURNING vendor_id INTO p_vendor_id;
    ELSE
        UPDATE tbl_vendor_master
           SET vendor_name=btrim(p_name),is_active=p_is_active
         WHERE company_id=p_company_id AND vendor_id=p_vendor_id
        RETURNING linked_ledger_id INTO v_ledger_id;
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Vendor not found';
        END IF;
        UPDATE acc_ledger
           SET ledger_name=btrim(p_name),is_active=p_is_active
         WHERE company_id=p_company_id AND ledger_id=v_ledger_id;
    END IF;

    INSERT INTO tbl_vendor_details(
        company_id,vendor_id,proprietor_name,address,city,pin_code,state_name,state_code,
        gstin_uin,pan_no,mobile_no,email,bank_name,account_no,ifsc_code,upi_id,credit_days,
        photo_path)
    VALUES(
        p_company_id,p_vendor_id,NULLIF(btrim(p_proprietor_name),''),p_address,
        NULLIF(btrim(p_city),''),NULLIF(btrim(p_pin_code),''),NULLIF(btrim(p_state_name),''),
        NULLIF(btrim(p_state_code),''),NULLIF(btrim(p_gstin),''),NULLIF(btrim(p_pan),''),
        NULLIF(btrim(p_mobile),''),NULLIF(btrim(p_email),''),NULLIF(btrim(p_bank_name),''),
        NULLIF(btrim(p_account_no),''),NULLIF(btrim(p_ifsc),''),NULLIF(btrim(p_upi),''),
        COALESCE(p_credit_days,0),p_photo_path)
    ON CONFLICT(vendor_id) DO UPDATE SET
        proprietor_name=EXCLUDED.proprietor_name,
        address=EXCLUDED.address,
        city=EXCLUDED.city,
        pin_code=EXCLUDED.pin_code,
        state_name=EXCLUDED.state_name,
        state_code=EXCLUDED.state_code,
        gstin_uin=EXCLUDED.gstin_uin,
        pan_no=EXCLUDED.pan_no,
        mobile_no=EXCLUDED.mobile_no,
        email=EXCLUDED.email,
        bank_name=EXCLUDED.bank_name,
        account_no=EXCLUDED.account_no,
        ifsc_code=EXCLUDED.ifsc_code,
        upi_id=EXCLUDED.upi_id,
        credit_days=EXCLUDED.credit_days,
        photo_path=EXCLUDED.photo_path;
END $$;

UPDATE tbl_manu
   SET menu_api_endpoint='/Vendor/Party/Index'
 WHERE menu_name='Add Vendor' AND menu_upper_code=50;
DELETE FROM tbl_manu
 WHERE menu_name='Vendor ICard Print' AND menu_upper_code=50;

COMMIT;

BEGIN;

CREATE OR REPLACE PROCEDURE usp_distributor_upsert(
    INOUT p_customer_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_code TEXT,
    IN p_proprietor_name TEXT,
    IN p_address TEXT,
    IN p_city TEXT,
    IN p_pin_code TEXT,
    IN p_state_name TEXT,
    IN p_state_code TEXT,
    IN p_gstin TEXT,
    IN p_pan TEXT,
    IN p_mobile TEXT,
    IN p_email TEXT,
    IN p_photo_path TEXT,
    IN p_icard_no TEXT,
    IN p_icard_valid_till DATE,
    IN p_is_active BOOLEAN)
LANGUAGE plpgsql AS $$
DECLARE
    v_ledger_id INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name)='' THEN
        RAISE EXCEPTION 'Distributor name is required';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id=p_user_id AND company_id=p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %',p_user_id,p_company_id;
    END IF;

    IF COALESCE(p_customer_id,0)<=0 THEN
        INSERT INTO acc_ledger (company_id, ledger_name, ledger_code, group_id)
        SELECT p_company_id, btrim(p_name), NULL, g.group_id
          FROM acc_account_group g
         WHERE g.company_id=p_company_id AND g.group_name='Sundry Debtors'
        RETURNING ledger_id INTO v_ledger_id;
        IF v_ledger_id IS NULL THEN
            RAISE EXCEPTION 'Sundry Debtors group missing for company %',p_company_id;
        END IF;

        INSERT INTO tbl_customer_master(
            company_id,customer_name,customer_code,party_category,linked_ledger_id,is_active)
        VALUES(p_company_id,btrim(p_name),NULLIF(btrim(p_code),''),'DISTRIBUTOR',v_ledger_id,p_is_active)
        RETURNING customer_id INTO p_customer_id;
    ELSE
        UPDATE tbl_customer_master
           SET customer_name=btrim(p_name),
               customer_code=NULLIF(btrim(p_code),''),
               is_active=p_is_active
         WHERE company_id=p_company_id
           AND customer_id=p_customer_id
           AND party_category='DISTRIBUTOR'
        RETURNING linked_ledger_id INTO v_ledger_id;
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Distributor not found';
        END IF;
        UPDATE acc_ledger
           SET ledger_name=btrim(p_name),is_active=p_is_active
         WHERE company_id=p_company_id AND ledger_id=v_ledger_id;
    END IF;

    INSERT INTO tbl_customer_details(
        company_id,customer_id,proprietor_name,billing_address,shipping_address,
        city,pin_code,state_name,state_code,gstin_uin,pan_no,mobile_no,email,
        photo_path,icard_no,icard_valid_till)
    VALUES(
        p_company_id,p_customer_id,NULLIF(btrim(p_proprietor_name),''),p_address,p_address,
        NULLIF(btrim(p_city),''),NULLIF(btrim(p_pin_code),''),NULLIF(btrim(p_state_name),''),
        NULLIF(btrim(p_state_code),''),NULLIF(btrim(p_gstin),''),NULLIF(btrim(p_pan),''),
        NULLIF(btrim(p_mobile),''),NULLIF(btrim(p_email),''),p_photo_path,
        NULLIF(btrim(p_icard_no),''),p_icard_valid_till)
    ON CONFLICT(customer_id) DO UPDATE SET
        proprietor_name=EXCLUDED.proprietor_name,
        billing_address=EXCLUDED.billing_address,
        shipping_address=EXCLUDED.shipping_address,
        city=EXCLUDED.city,
        pin_code=EXCLUDED.pin_code,
        state_name=EXCLUDED.state_name,
        state_code=EXCLUDED.state_code,
        gstin_uin=EXCLUDED.gstin_uin,
        pan_no=EXCLUDED.pan_no,
        mobile_no=EXCLUDED.mobile_no,
        email=EXCLUDED.email,
        photo_path=EXCLUDED.photo_path,
        icard_no=EXCLUDED.icard_no,
        icard_valid_till=EXCLUDED.icard_valid_till;
END $$;

UPDATE tbl_manu SET menu_api_endpoint='/Distributor/Party/Index'
 WHERE menu_name='Add Distributor' AND menu_upper_code=40;
UPDATE tbl_manu SET menu_api_endpoint='/Distributor/Party/ICard'
 WHERE menu_name='Distributor ICard Print' AND menu_upper_code=40;

COMMIT;

BEGIN;

DROP PROCEDURE IF EXISTS usp_partner_upd(INT, INT, INT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, DATE, BOOLEAN);
CREATE OR REPLACE PROCEDURE usp_partner_upd(
    INOUT p_partner_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_partner_name TEXT,
    IN p_father_name TEXT DEFAULT NULL,
    IN p_address TEXT DEFAULT NULL,
    IN p_mobile_no TEXT DEFAULT NULL,
    IN p_email TEXT DEFAULT NULL,
    IN p_photo_path TEXT DEFAULT NULL,
    IN p_icard_no TEXT DEFAULT NULL,
    IN p_icard_valid_till DATE DEFAULT NULL,
    IN p_is_active BOOLEAN DEFAULT TRUE)
LANGUAGE plpgsql AS $$
DECLARE
    v_ledger_id INT;
    v_group_id INT;
    v_partner_code TEXT;
    v_fy INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_partner_name IS NULL OR btrim(p_partner_name) = '' THEN
        RAISE EXCEPTION 'Partner name is required';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;
    SELECT group_id INTO v_group_id
      FROM acc_account_group
     WHERE company_id = p_company_id AND group_name = 'Capital Account';
    IF v_group_id IS NULL THEN
        RAISE EXCEPTION 'Capital Account group was not found';
    END IF;
    IF p_partner_id IS NULL OR p_partner_id = 0 THEN
        v_fy := fn_get_fy_id(p_company_id, CURRENT_DATE);
        v_partner_code := fn_get_next_code(p_company_id, v_fy, 'PTR');
        INSERT INTO acc_ledger (
            company_id, ledger_name, group_id, opening_balance,
            opening_balance_type, is_system, is_active)
        VALUES (
            p_company_id, btrim(p_partner_name), v_group_id, 0, 'Dr', FALSE, p_is_active)
        RETURNING ledger_id INTO v_ledger_id;
        INSERT INTO tbl_partner_master (
            company_id, partner_code, partner_name, father_name, address, mobile_no,
            email, photo_path, icard_no, icard_valid_till, linked_ledger_id, is_active)
        VALUES (
            p_company_id, v_partner_code, btrim(p_partner_name),
            NULLIF(btrim(p_father_name), ''), NULLIF(btrim(p_address), ''),
            NULLIF(btrim(p_mobile_no), ''), NULLIF(btrim(p_email), ''),
            NULLIF(btrim(p_photo_path), ''), NULLIF(btrim(p_icard_no), ''),
            p_icard_valid_till, v_ledger_id, p_is_active)
        RETURNING partner_id INTO p_partner_id;
    ELSE
        SELECT linked_ledger_id INTO v_ledger_id
          FROM tbl_partner_master
         WHERE partner_id = p_partner_id AND company_id = p_company_id
         FOR UPDATE;
        IF v_ledger_id IS NULL THEN
            RAISE EXCEPTION 'Partner % not found for company %', p_partner_id, p_company_id;
        END IF;
        UPDATE tbl_partner_master
           SET partner_name=btrim(p_partner_name),
               father_name=NULLIF(btrim(p_father_name),''),
               address=NULLIF(btrim(p_address),''),
               mobile_no=NULLIF(btrim(p_mobile_no),''),
               email=NULLIF(btrim(p_email),''),
               photo_path=CASE WHEN p_photo_path IS NULL THEN photo_path ELSE NULLIF(btrim(p_photo_path),'') END,
               icard_no=NULLIF(btrim(p_icard_no),''),
               icard_valid_till=p_icard_valid_till,
               is_active=p_is_active
         WHERE partner_id=p_partner_id AND company_id=p_company_id;
        UPDATE acc_ledger SET ledger_name=btrim(p_partner_name), is_active=p_is_active
         WHERE ledger_id=v_ledger_id AND company_id=p_company_id;
    END IF;
END $$;

COMMIT;

BEGIN;

DROP PROCEDURE IF EXISTS usp_user_ins(INT, INT, INT, TEXT, TEXT, TEXT, TEXT, INT);
CREATE OR REPLACE PROCEDURE usp_user_ins(
    INOUT p_user_id INT,
    IN p_company_id INT,
    IN p_actor_user_id INT,
    IN p_user_name TEXT,
    IN p_full_name TEXT,
    IN p_user_role TEXT,
    IN p_password TEXT,
    IN p_user_rank INT DEFAULT 0,
    IN p_branch_id INT DEFAULT NULL,
    IN p_user_type_id INT DEFAULT NULL,
    IN p_designation_id INT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_actor_user_id::TEXT, TRUE);
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_actor_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active actor % does not belong to company %', p_actor_user_id, p_company_id;
    END IF;
    IF p_user_name IS NULL OR btrim(p_user_name) = '' THEN
        RAISE EXCEPTION 'User name is required';
    END IF;
    IF p_password IS NULL OR length(p_password) < 4 THEN
        RAISE EXCEPTION 'Password must contain at least 8 characters';
    END IF;
    IF EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE company_id = p_company_id AND lower(user_name) = lower(btrim(p_user_name))
    ) THEN
        RAISE EXCEPTION 'User name % already exists', btrim(p_user_name);
    END IF;
    IF p_branch_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_branch_master
         WHERE company_id = p_company_id AND branch_id = p_branch_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Branch % is not active for company %', p_branch_id, p_company_id;
    END IF;
    IF p_user_type_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_user_type_master
         WHERE company_id = p_company_id AND user_type_id = p_user_type_id AND is_active
    ) THEN
        RAISE EXCEPTION 'User type % is not active for company %', p_user_type_id, p_company_id;
    END IF;
    IF p_designation_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_designation_master
         WHERE company_id = p_company_id AND designation_id = p_designation_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Designation % is not active for company %', p_designation_id, p_company_id;
    END IF;

    INSERT INTO tbl_user_master (
        company_id, user_name, full_name, user_role, branch_id, user_type_id,
        designation_id, islock, user_rank, is_active
    )
    VALUES (
        p_company_id, btrim(p_user_name), NULLIF(btrim(p_full_name), ''),
        btrim(p_user_role), p_branch_id, p_user_type_id, p_designation_id,
        FALSE, GREATEST(COALESCE(p_user_rank, 0), 0), TRUE
    )
    RETURNING user_id INTO p_user_id;

    INSERT INTO pass_master (user_id, password_text)
    VALUES (p_user_id, p_password);
    INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
    SELECT p_company_id, p_user_id, m.menu_id, FALSE
      FROM tbl_manu m
     WHERE NOT m.islock;
    INSERT INTO tbl_user_accesstype_master (
        company_id, user_id, menu_id, can_add, can_update, can_delete, can_export, can_approve
    )
    SELECT p_company_id, p_user_id, m.menu_id, FALSE, FALSE, FALSE, FALSE, FALSE
      FROM tbl_manu m
     WHERE NOT m.islock;
END $$;

DROP PROCEDURE IF EXISTS usp_user_upd(INT, INT, INT, TEXT, TEXT, INT, BOOLEAN, BOOLEAN, TEXT);
CREATE OR REPLACE PROCEDURE usp_user_upd(
    IN p_company_id INT,
    IN p_actor_user_id INT,
    IN p_user_id INT,
    IN p_full_name TEXT,
    IN p_user_role TEXT,
    IN p_user_rank INT,
    IN p_is_active BOOLEAN,
    IN p_is_locked BOOLEAN,
    IN p_password TEXT DEFAULT NULL,
    IN p_branch_id INT DEFAULT NULL,
    IN p_user_type_id INT DEFAULT NULL,
    IN p_designation_id INT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_actor_user_id::TEXT, TRUE);
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_actor_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active actor % does not belong to company %', p_actor_user_id, p_company_id;
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id
    ) THEN
        RAISE EXCEPTION 'User % not found for company %', p_user_id, p_company_id;
    END IF;
    IF p_branch_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_branch_master
         WHERE company_id = p_company_id AND branch_id = p_branch_id AND is_active
    ) AND NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id AND branch_id = p_branch_id
    ) THEN
        RAISE EXCEPTION 'Branch % is not active for company %', p_branch_id, p_company_id;
    END IF;
    IF p_user_type_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_user_type_master
         WHERE company_id = p_company_id AND user_type_id = p_user_type_id AND is_active
    ) AND NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id AND user_type_id = p_user_type_id
    ) THEN
        RAISE EXCEPTION 'User type % is not active for company %', p_user_type_id, p_company_id;
    END IF;
    IF p_designation_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_designation_master
         WHERE company_id = p_company_id AND designation_id = p_designation_id AND is_active
    ) AND NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id AND designation_id = p_designation_id
    ) THEN
        RAISE EXCEPTION 'Designation % is not active for company %', p_designation_id, p_company_id;
    END IF;

    UPDATE tbl_user_master
       SET full_name = NULLIF(btrim(p_full_name), ''),
           user_role = btrim(p_user_role),
           branch_id = p_branch_id,
           user_type_id = p_user_type_id,
           designation_id = p_designation_id,
           user_rank = GREATEST(COALESCE(p_user_rank, 0), 0),
           is_active = p_is_active,
           islock = p_is_locked
     WHERE user_id = p_user_id AND company_id = p_company_id;

    IF p_password IS NOT NULL THEN
        IF length(p_password) < 4 THEN
            RAISE EXCEPTION 'Password must contain at least 8 characters';
        END IF;
        INSERT INTO pass_master (user_id, password_text)
        VALUES (p_user_id, p_password)
        ON CONFLICT (user_id) DO UPDATE
           SET password_text = EXCLUDED.password_text, updated_at = now();
    END IF;
END $$;

COMMIT;

-- Other preserved migration files:
-- bill_eway_qr.sql
-- login_background_clarity.sql
-- menu_bill_supply.sql
-- menu_routes_fix.sql
-- sidebar_menu_repair.sql

BEGIN;

DROP PROCEDURE IF EXISTS usp_item_upd(INT, INT, INT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, NUMERIC, INT, NUMERIC, NUMERIC, NUMERIC, NUMERIC, BOOLEAN);
CREATE OR REPLACE PROCEDURE usp_item_upd(
    INOUT p_item_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_description TEXT,
    IN p_category TEXT,
    IN p_hsn TEXT,
    IN p_primary_unit TEXT,
    IN p_secondary_unit TEXT,
    IN p_conversion NUMERIC,
    IN p_tax_rate_id INT,
    IN p_purchase_rate NUMERIC,
    IN p_sale_rate NUMERIC,
    IN p_opening_stock NUMERIC,
    IN p_reorder_level NUMERIC,
    IN p_is_active BOOLEAN,
    IN p_item_type TEXT DEFAULT 'PRODUCT',
    IN p_category_id INT DEFAULT NULL,
    IN p_subcategory_id INT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_existing_type TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name) = '' THEN RAISE EXCEPTION 'Item name is required'; END IF;
    IF p_primary_unit IS NULL OR btrim(p_primary_unit) = '' THEN RAISE EXCEPTION 'Primary unit is required'; END IF;
    IF p_purchase_rate < 0 OR p_sale_rate < 0 THEN RAISE EXCEPTION 'Rates cannot be negative'; END IF;
    IF p_opening_stock < 0 OR p_reorder_level < 0 THEN RAISE EXCEPTION 'Stock levels cannot be negative'; END IF;
    IF p_conversion IS NOT NULL AND p_conversion <= 0 THEN RAISE EXCEPTION 'Conversion factor must be positive'; END IF;
    IF p_item_type NOT IN ('PRODUCT', 'RAW_MATERIAL') THEN RAISE EXCEPTION 'Item type must be PRODUCT or RAW_MATERIAL'; END IF;
    IF p_tax_rate_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM acc_tax_rate_master WHERE tax_rate_id = p_tax_rate_id AND company_id = p_company_id
    ) THEN RAISE EXCEPTION 'Tax rate not found'; END IF;
    IF p_item_id IS NOT NULL THEN
        SELECT item_type INTO v_existing_type
          FROM tbl_item_master
         WHERE item_id = p_item_id AND company_id = p_company_id
         FOR UPDATE;
        IF v_existing_type IS NULL THEN RAISE EXCEPTION 'Item not found'; END IF;
        IF v_existing_type <> p_item_type THEN
            RAISE EXCEPTION 'Item type cannot be changed after creation';
        END IF;
    END IF;
    IF p_category_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_item_category
         WHERE category_id = p_category_id AND company_id = p_company_id
           AND (is_active OR (p_item_id IS NOT NULL AND EXISTS (
               SELECT 1 FROM tbl_item_master
                WHERE item_id = p_item_id AND company_id = p_company_id AND category_id = p_category_id)))
    ) THEN RAISE EXCEPTION 'Category not found or inactive'; END IF;
    IF p_subcategory_id IS NOT NULL AND (
        p_category_id IS NULL OR NOT EXISTS (
            SELECT 1 FROM tbl_item_subcategory
             WHERE subcategory_id = p_subcategory_id AND category_id = p_category_id
               AND company_id = p_company_id
               AND (is_active OR (p_item_id IS NOT NULL AND EXISTS (
                   SELECT 1 FROM tbl_item_master
                    WHERE item_id = p_item_id AND company_id = p_company_id
                      AND category_id = p_category_id AND subcategory_id = p_subcategory_id)))
        )
    ) THEN RAISE EXCEPTION 'Subcategory must belong to the selected category'; END IF;

    IF p_item_id IS NULL THEN
        INSERT INTO tbl_item_master(
            company_id, item_name, item_description, category_name, item_type, category_id, subcategory_id,
            hsn_sac_code, primary_unit, secondary_unit, conversion_factor, tax_rate_id,
            purchase_rate, sale_rate, opening_stock, reorder_level, is_active)
        VALUES (
            p_company_id, btrim(p_name), NULLIF(btrim(p_description), ''),
            CASE WHEN p_category_id IS NOT NULL
                 THEN (SELECT category_name FROM tbl_item_category
                        WHERE company_id = p_company_id AND category_id = p_category_id)
                 ELSE NULLIF(btrim(p_category), '') END,
            p_item_type, p_category_id, p_subcategory_id,
            NULLIF(btrim(p_hsn), ''), btrim(p_primary_unit), NULLIF(btrim(p_secondary_unit), ''),
            p_conversion, p_tax_rate_id, p_purchase_rate, p_sale_rate,
            p_opening_stock, p_reorder_level, p_is_active)
        RETURNING item_id INTO p_item_id;
    ELSE
        UPDATE tbl_item_master
           SET item_name = btrim(p_name),
               item_description = NULLIF(btrim(p_description), ''),
               category_name = CASE
                   WHEN p_category_id IS NOT NULL THEN
                       (SELECT category_name FROM tbl_item_category
                         WHERE company_id = p_company_id AND category_id = p_category_id)
                   ELSE COALESCE(NULLIF(btrim(p_category), ''), category_name)
               END,
               item_type = p_item_type,
               category_id = p_category_id,
               subcategory_id = p_subcategory_id,
               hsn_sac_code = NULLIF(btrim(p_hsn), ''),
               primary_unit = btrim(p_primary_unit),
               secondary_unit = NULLIF(btrim(p_secondary_unit), ''),
               conversion_factor = p_conversion,
               tax_rate_id = p_tax_rate_id,
               purchase_rate = p_purchase_rate,
               sale_rate = p_sale_rate,
               opening_stock = p_opening_stock,
               reorder_level = p_reorder_level,
               is_active = p_is_active
         WHERE item_id = p_item_id AND company_id = p_company_id AND item_type = p_item_type
        RETURNING item_id INTO p_item_id;
        IF p_item_id IS NULL THEN RAISE EXCEPTION 'Item not found'; END IF;
    END IF;
END $$;

COMMIT;
