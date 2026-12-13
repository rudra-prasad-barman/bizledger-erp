-- Step 7: shop mode, simple sidebar, and general expense voucher posting.
-- Date: 2026-12-05
-- Rollback note: restore from the Step 1 backup if needed; no destructive rollback is defined.

BEGIN;

ALTER TABLE tbl_company_profile
    ADD COLUMN IF NOT EXISTS shop_mode BOOLEAN NOT NULL DEFAULT TRUE,
    ADD COLUMN IF NOT EXISTS show_simple_meanings BOOLEAN NOT NULL DEFAULT TRUE;

CREATE TABLE IF NOT EXISTS tbl_shop_expense (
    expense_id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode VARCHAR(20) NOT NULL,
    expense_date DATE NOT NULL,
    expense_type TEXT NOT NULL,
    expense_ledger_id INT NOT NULL,
    amount NUMERIC(14,2) NOT NULL CHECK (amount>0),
    payment_mode_id INT,
    bank_account_id INT,
    vendor_id INT,
    narration TEXT,
    receipt_path TEXT,
    voucher_id BIGINT,
    status TEXT NOT NULL DEFAULT 'POSTED',
    created_by INT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

DO $$
DECLARE v_company RECORD;
DECLARE v_group RECORD;
DECLARE v_ledger INT;
DECLARE v_type RECORD;
BEGIN
    PERFORM set_config('app.user_id','1',TRUE);
    PERFORM set_config('app.branch_bcode','001',TRUE);
    FOR v_company IN SELECT company_id FROM tbl_company_profile LOOP
        FOR v_type IN
            SELECT * FROM (VALUES
                ('Freight','Direct Expenses'),
                ('Loading','Direct Expenses'),
                ('Packing','Direct Expenses'),
                ('Rent','Indirect Expenses'),
                ('Electricity','Indirect Expenses'),
                ('Salary','Indirect Expenses'),
                ('Tea','Indirect Expenses'),
                ('Transport','Indirect Expenses'),
                ('Stock Loss / Damage','Indirect Expenses')
            ) t(expense_type,group_name)
        LOOP
            SELECT g.group_id INTO v_group
              FROM acc_account_group g
             WHERE g.company_id=v_company.company_id
               AND g.group_name=v_type.group_name;
            IF v_group.group_id IS NOT NULL THEN
                INSERT INTO acc_ledger (
                    company_id,ledger_name,ledger_code,group_id,is_system,is_active,bcode)
                VALUES (
                    v_company.company_id,v_type.expense_type,
                    'EXP_'||upper(regexp_replace(v_type.expense_type,'[^A-Za-z0-9]+','_','g')),
                    v_group.group_id,FALSE,TRUE,'001')
                ON CONFLICT (company_id,ledger_name) DO UPDATE
                   SET group_id=EXCLUDED.group_id,is_active=TRUE;
            END IF;
        END LOOP;
    END LOOP;
END $$;

DROP PROCEDURE IF EXISTS usp_shop_expense_post(
    BIGINT,INT,INT,DATE,TEXT,NUMERIC,INT,INT,INT,TEXT,TEXT,TEXT);
CREATE OR REPLACE PROCEDURE usp_shop_expense_post(
    INOUT p_expense_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_expense_date DATE,
    IN p_expense_type TEXT,
    IN p_amount NUMERIC,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_vendor_id INT DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_receipt_path TEXT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_bcode TEXT;
    v_ledger INT;
    v_payment_ledger INT;
    v_party_ledger INT;
    v_voucher_id BIGINT;
    v_fy INT;
    v_voucher_no TEXT;
    v_voucher_type TEXT;
BEGIN
    PERFORM set_config('app.user_id',p_user_id::TEXT,TRUE);
    PERFORM set_config('app.branch_bcode',COALESCE(p_bcode,''),TRUE);
    v_bcode:=fn_resolve_user_bcode(p_company_id,p_user_id,p_bcode);
    IF p_expense_date IS NULL OR p_amount IS NULL OR p_amount<=0 THEN
        RAISE EXCEPTION 'Expense date and a positive amount are required';
    END IF;
    SELECT ledger_id INTO v_ledger
      FROM acc_ledger
     WHERE company_id=p_company_id
       AND ledger_name=p_expense_type
       AND is_active;
    IF v_ledger IS NULL THEN
        RAISE EXCEPTION 'Expense type % is not configured',p_expense_type;
    END IF;

    IF p_payment_mode_id IS NULL AND p_vendor_id IS NULL THEN
        RAISE EXCEPTION 'Choose a payment mode or vendor for the expense';
    END IF;
    IF p_payment_mode_id IS NOT NULL THEN
        SELECT CASE pm.mode_type
                   WHEN 'CASH' THEN fn_get_system_ledger(p_company_id,'SYS_CASH')
                   ELSE b.linked_ledger_id END
          INTO v_payment_ledger
          FROM tbl_payment_mode pm
          LEFT JOIN acc_company_bank b
            ON b.company_id=pm.company_id
           AND b.account_id=p_bank_account_id
           AND b.is_active
         WHERE pm.company_id=p_company_id
           AND pm.mode_id=p_payment_mode_id
           AND pm.is_active;
        IF v_payment_ledger IS NULL THEN
            RAISE EXCEPTION 'Choose a valid cash or bank payment account';
        END IF;
        v_voucher_type:='PAYMENT';
    ELSE
        SELECT linked_ledger_id INTO v_party_ledger
          FROM tbl_vendor_master
         WHERE company_id=p_company_id AND vendor_id=p_vendor_id AND is_active;
        IF v_party_ledger IS NULL THEN
            RAISE EXCEPTION 'Choose an active vendor';
        END IF;
        v_voucher_type:='JOURNAL';
    END IF;

    v_fy:=fn_get_fy_id(p_company_id,p_expense_date);
    v_voucher_no:=fn_get_next_voucher_no(p_company_id,v_fy,v_voucher_type);
    INSERT INTO tbl_voucher_master (
        company_id,fy_id,voucher_no,voucher_type,voucher_status,voucher_date,
        party_type,vendor_id,narration,created_by,transaction_amount,
        paid_amount,balance_due,payment_status)
    VALUES (
        p_company_id,v_fy,v_voucher_no,v_voucher_type,'POSTED',p_expense_date,
        CASE WHEN p_vendor_id IS NULL THEN 'NONE' ELSE 'VENDOR' END,
        p_vendor_id,p_narration,p_user_id,p_amount,
        CASE WHEN p_payment_mode_id IS NULL THEN 0 ELSE p_amount END,
        CASE WHEN p_payment_mode_id IS NULL THEN p_amount ELSE 0 END,
        CASE WHEN p_payment_mode_id IS NULL THEN 'UNPAID' ELSE 'PAID' END)
    RETURNING voucher_id INTO v_voucher_id;

    PERFORM fn_post_line(p_company_id,v_voucher_id,p_expense_date,v_ledger,'Dr',p_amount,
        p_expense_type,NULL,NULL,'VOUCHER_LINE',p_narration);
    IF v_payment_ledger IS NOT NULL THEN
        PERFORM fn_post_line(p_company_id,v_voucher_id,p_expense_date,v_payment_ledger,'Cr',p_amount,
            NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    ELSE
        PERFORM fn_post_line(p_company_id,v_voucher_id,p_expense_date,v_party_ledger,'Cr',p_amount,
            NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    END IF;

    INSERT INTO tbl_shop_expense (
        company_id,bcode,expense_date,expense_type,expense_ledger_id,amount,
        payment_mode_id,bank_account_id,vendor_id,narration,receipt_path,voucher_id,
        status,created_by)
    VALUES (
        p_company_id,v_bcode,p_expense_date,p_expense_type,v_ledger,p_amount,
        p_payment_mode_id,p_bank_account_id,p_vendor_id,p_narration,p_receipt_path,
        v_voucher_id,'POSTED',p_user_id)
    RETURNING expense_id INTO p_expense_id;
END $$;

INSERT INTO tbl_manu (
    menu_name,menu_api_endpoint,menu_icon,manu_code,menu_upper_code,display_order,islock)
SELECT 'Expenses','/Expenses/Expense/Index','fa-solid fa-receipt',
       NULL,90,2,FALSE
 WHERE NOT EXISTS (
    SELECT 1 FROM tbl_manu WHERE menu_api_endpoint='/Expenses/Expense/Index');

 INSERT INTO tbl_manu (
     menu_name,menu_api_endpoint,menu_icon,manu_code,menu_upper_code,display_order,islock)
 SELECT 'Customers','/Parties/Party/Index','fa-solid fa-users',
        NULL,80,5,FALSE
  WHERE NOT EXISTS (
     SELECT 1 FROM tbl_manu WHERE menu_api_endpoint='/Parties/Party/Index');

COMMIT;
