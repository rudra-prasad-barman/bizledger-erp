-- =====================================================================
-- BizLedger ERP - STORED PROCEDURES
-- File order: 3 of 4 (table.txt, fn.txt, sp.txt, data.txt)
-- Run after fn.txt.
--
-- Rules:
--   - Procedures do not COMMIT. The API controls the transaction.
--   - Every procedure sets app.user_id so the audit trigger knows who acted.
--   - INOUT parameters return values to the caller.
--
-- Corrections in this version (see CHANGELOG):
--   [FIX-1] usp_voucher_cancel: next_emi_date after an EMI cancel now uses
--           paid_installments - 1 (the value after the decrement).
-- =====================================================================


-- ---------------------------------------------------------------------
-- PART 1 : SETUP AND MASTER PROCEDURES
-- ---------------------------------------------------------------------

CREATE OR REPLACE PROCEDURE usp_company_setup(
    INOUT p_fy_id      INT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_fy_label   TEXT,
    IN    p_fy_start   DATE,
    IN    p_fy_end     DATE)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);

    INSERT INTO tbl_branch_master (company_id, branch_name, is_active)
    VALUES (p_company_id, 'Head Office', TRUE)
    ON CONFLICT (company_id, branch_name) DO NOTHING;

    INSERT INTO acc_financial_year (company_id, fy_label, start_date, end_date)
    VALUES (p_company_id, p_fy_label, p_fy_start, p_fy_end)
    RETURNING fy_id INTO p_fy_id;

    INSERT INTO acc_account_group (company_id, group_name, nature, affects_gross_profit, is_system) VALUES
        (p_company_id, 'Cash-in-Hand',      'ASSET',     FALSE, TRUE),
        (p_company_id, 'Bank Accounts',     'ASSET',     FALSE, TRUE),
        (p_company_id, 'Sundry Debtors',    'ASSET',     FALSE, TRUE),
        (p_company_id, 'Input Tax Credit',  'ASSET',     FALSE, TRUE),
        (p_company_id, 'Sundry Creditors',  'LIABILITY', FALSE, TRUE),
        (p_company_id, 'Duties & Taxes',    'LIABILITY', FALSE, TRUE),
        (p_company_id, 'Secured Loans',     'LIABILITY', FALSE, TRUE),
        (p_company_id, 'Unsecured Loans',   'LIABILITY', FALSE, TRUE),
        (p_company_id, 'Capital Account',   'LIABILITY', FALSE, TRUE),
        (p_company_id, 'Sales Accounts',    'INCOME',    TRUE,  TRUE),
        (p_company_id, 'Direct Income',     'INCOME',    TRUE,  TRUE),
        (p_company_id, 'Indirect Income',   'INCOME',    FALSE, TRUE),
        (p_company_id, 'Purchase Accounts', 'EXPENSE',   TRUE,  TRUE),
        (p_company_id, 'Direct Expenses',   'EXPENSE',   TRUE,  TRUE),
        (p_company_id, 'Indirect Expenses', 'EXPENSE',   FALSE, TRUE);

    INSERT INTO acc_cost_center (company_id, center_name) VALUES (p_company_id, 'Head Office');

    INSERT INTO acc_ledger (company_id, ledger_name, ledger_code, group_id, is_system)
    SELECT p_company_id, v.name, v.code, g.group_id, TRUE
      FROM (VALUES
        ('Sales Account',         'SYS_SALES',          'Sales Accounts'),
        ('Purchase Account',      'SYS_PURCHASE',       'Purchase Accounts'),
        ('Output CGST',           'SYS_CGST_OUT',       'Duties & Taxes'),
        ('Output SGST',           'SYS_SGST_OUT',       'Duties & Taxes'),
        ('Output IGST',           'SYS_IGST_OUT',       'Duties & Taxes'),
        ('Input CGST',            'SYS_CGST_IN',        'Input Tax Credit'),
        ('Input SGST',            'SYS_SGST_IN',        'Input Tax Credit'),
        ('Input IGST',            'SYS_IGST_IN',        'Input Tax Credit'),
        ('Round Off',             'SYS_ROUND_OFF',      'Indirect Expenses'),
        ('Cash Account',          'SYS_CASH',           'Cash-in-Hand'),
        ('Vehicle Trip Income',   'SYS_TRIP_INCOME',    'Direct Income'),
        ('Fuel Expense',          'SYS_EXP_FUEL',       'Direct Expenses'),
        ('Vehicle Maintenance',   'SYS_EXP_MAINTENANCE','Direct Expenses'),
        ('Vehicle Insurance',     'SYS_EXP_INSURANCE',  'Direct Expenses'),
        ('Vehicle Permit',        'SYS_EXP_PERMIT',     'Direct Expenses'),
        ('Driver Expense',        'SYS_EXP_DRIVER',     'Direct Expenses'),
        ('Vehicle PUC',           'SYS_EXP_PUC',        'Direct Expenses'),
        ('Vehicle Fitness',       'SYS_EXP_FITNESS',    'Direct Expenses'),
        ('Other Vehicle Expense', 'SYS_EXP_OTHER',      'Indirect Expenses'),
        ('Loan Penalty',          'SYS_LOAN_PENALTY',   'Indirect Expenses'),
        ('Salary Expense',        'SYS_EXP_SALARY',     'Indirect Expenses')
      ) AS v(name, code, grp)
      JOIN acc_account_group g ON g.company_id = p_company_id AND g.group_name = v.grp;

    INSERT INTO tbl_code_sequence (company_id, fy_id, voucher_type, prefix)
    SELECT p_company_id, p_fy_id, t.vt, t.pfx FROM (VALUES
        ('SALE','SL/'), ('PURCHASE','PU/'), ('RECEIPT','RC/'), ('PAYMENT','PM/'),
        ('CONTRA','CT/'), ('JOURNAL','JV/'), ('VEHICLE_TRIP','VT/'), ('LOAN_EMI','LE/')
    ) AS t(vt, pfx);

    INSERT INTO tbl_code_sequence (company_id, fy_id, entity_code, voucher_type, prefix)
    SELECT p_company_id, p_fy_id, t.entity_code, 'CODE_' || t.entity_code, t.entity_code || '-'
      FROM (VALUES ('PTR'), ('DST'), ('VND'), ('CUST'), ('EMP'), ('STK')) AS t(entity_code);
END $$;

CREATE OR REPLACE PROCEDURE usp_party_ins(
    INOUT p_party_id INT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_party_type TEXT,
    IN    p_name       TEXT,
    IN    p_code       TEXT DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_ledger INT; v_group TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    IF p_party_type NOT IN ('CUSTOMER','VENDOR') THEN
        RAISE EXCEPTION 'Invalid party type %', p_party_type;
    END IF;
    v_group := CASE WHEN p_party_type = 'CUSTOMER' THEN 'Sundry Debtors' ELSE 'Sundry Creditors' END;

    INSERT INTO acc_ledger (company_id, ledger_name, ledger_code, group_id)
    SELECT p_company_id, p_name, NULL, g.group_id
      FROM acc_account_group g
     WHERE g.company_id = p_company_id AND g.group_name = v_group
    RETURNING ledger_id INTO v_ledger;
    IF v_ledger IS NULL THEN
        RAISE EXCEPTION 'Group % missing for company %', v_group, p_company_id;
    END IF;

    IF p_party_type = 'CUSTOMER' THEN
        INSERT INTO tbl_customer_master (company_id, customer_name, customer_code, linked_ledger_id)
        VALUES (p_company_id, p_name, p_code, v_ledger) RETURNING customer_id INTO p_party_id;
    ELSE
        INSERT INTO tbl_vendor_master (company_id, vendor_name, vendor_code, linked_ledger_id)
        VALUES (p_company_id, p_name, p_code, v_ledger) RETURNING vendor_id INTO p_party_id;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_party_upd(
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_party_type TEXT,
    IN p_party_id INT,
    IN p_name TEXT,
    IN p_code TEXT,
    IN p_is_active BOOLEAN,
    IN p_details JSONB)
LANGUAGE plpgsql AS $$
DECLARE v_ledger INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_party_type NOT IN ('CUSTOMER','VENDOR') THEN
        RAISE EXCEPTION 'Invalid party type %', p_party_type;
    END IF;
    IF p_name IS NULL OR btrim(p_name) = '' THEN RAISE EXCEPTION 'Party name is required'; END IF;

    IF p_party_type = 'CUSTOMER' THEN
        IF NULLIF(p_details->>'districtId','') IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM tbl_district_master d
             WHERE d.district_id=(p_details->>'districtId')::INT
               AND d.is_active
               AND (NULLIF(p_details->>'stateId','') IS NULL OR d.state_id=(p_details->>'stateId')::INT)
        ) THEN
            RAISE EXCEPTION 'Choose a district belonging to the selected state';
        END IF;
        UPDATE tbl_customer_master
           SET customer_name=btrim(p_name), customer_code=NULLIF(btrim(p_code),''), is_active=p_is_active
         WHERE customer_id=p_party_id AND company_id=p_company_id
        RETURNING linked_ledger_id INTO v_ledger;
        IF NOT FOUND THEN RAISE EXCEPTION 'Customer not found'; END IF;
        UPDATE acc_ledger SET ledger_name=btrim(p_name), is_active=p_is_active
         WHERE ledger_id=v_ledger AND company_id=p_company_id;
        INSERT INTO tbl_customer_details(
            company_id, customer_id, billing_address, shipping_address,
            city, pin_code, state_id, district_id, state_name, state_code, gstin_uin, pan_no,
            mobile_no, email, credit_limit, credit_days)
        VALUES(p_company_id,p_party_id,p_details->>'billingAddress',
               p_details->>'shippingAddress',p_details->>'city',p_details->>'pinCode',
               COALESCE(
                   NULLIF(p_details->>'stateId','')::INT,
                   (SELECT state_id FROM tbl_state_master
                     WHERE state_code = NULLIF(btrim(p_details->>'stateCode'), '')),
                   (SELECT state_id FROM tbl_state_master
                     WHERE lower(state_name) = lower(NULLIF(btrim(p_details->>'stateName'), '')))),
               NULLIF(p_details->>'districtId','')::INT,
               p_details->>'stateName',p_details->>'stateCode',p_details->>'gstin',
               p_details->>'pan',p_details->>'mobile',p_details->>'email',
               COALESCE((p_details->>'creditLimit')::NUMERIC,0),
               COALESCE((p_details->>'creditDays')::INT,0))
        ON CONFLICT (customer_id) DO UPDATE SET
            billing_address=EXCLUDED.billing_address,
            shipping_address=EXCLUDED.shipping_address,
            city=EXCLUDED.city,
            pin_code=EXCLUDED.pin_code,
            state_id=EXCLUDED.state_id,
            district_id=EXCLUDED.district_id,
            state_name=EXCLUDED.state_name,
            state_code=EXCLUDED.state_code,
            gstin_uin=EXCLUDED.gstin_uin,
            pan_no=EXCLUDED.pan_no,
            mobile_no=EXCLUDED.mobile_no,
            email=EXCLUDED.email,
            credit_limit=EXCLUDED.credit_limit,
            credit_days=EXCLUDED.credit_days;
    ELSE
        IF NULLIF(p_details->>'districtId','') IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM tbl_district_master d
             WHERE d.district_id=(p_details->>'districtId')::INT
               AND d.is_active
               AND (NULLIF(p_details->>'stateId','') IS NULL OR d.state_id=(p_details->>'stateId')::INT)
        ) THEN
            RAISE EXCEPTION 'Choose a district belonging to the selected state';
        END IF;
        UPDATE tbl_vendor_master
           SET vendor_name=btrim(p_name), vendor_code=NULLIF(btrim(p_code),''), is_active=p_is_active
         WHERE vendor_id=p_party_id AND company_id=p_company_id
        RETURNING linked_ledger_id INTO v_ledger;
        IF NOT FOUND THEN RAISE EXCEPTION 'Vendor not found'; END IF;
        UPDATE acc_ledger SET ledger_name=btrim(p_name), is_active=p_is_active
         WHERE ledger_id=v_ledger AND company_id=p_company_id;
        INSERT INTO tbl_vendor_details(
            company_id, vendor_id, address, city, pin_code, state_id, district_id,
            state_name, state_code, gstin_uin, pan_no, mobile_no, email,
            bank_name, account_no, ifsc_code, upi_id, credit_days)
        VALUES(p_company_id,p_party_id,p_details->>'address',
               p_details->>'city',p_details->>'pinCode',
               COALESCE(
                   NULLIF(p_details->>'stateId','')::INT,
                   (SELECT state_id FROM tbl_state_master
                     WHERE state_code = NULLIF(btrim(p_details->>'stateCode'), '')),
                   (SELECT state_id FROM tbl_state_master
                     WHERE lower(state_name) = lower(NULLIF(btrim(p_details->>'stateName'), '')))),
               NULLIF(p_details->>'districtId','')::INT,
               p_details->>'stateName',
               p_details->>'stateCode',p_details->>'gstin',p_details->>'pan',
               p_details->>'mobile',p_details->>'email',p_details->>'bankName',
               p_details->>'accountNo',p_details->>'ifsc',p_details->>'upi',
               COALESCE((p_details->>'creditDays')::INT,0))
        ON CONFLICT (vendor_id) DO UPDATE SET
            address=EXCLUDED.address,
            city=EXCLUDED.city,
            pin_code=EXCLUDED.pin_code,
            state_id=EXCLUDED.state_id,
            district_id=EXCLUDED.district_id,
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
            credit_days=EXCLUDED.credit_days;
    END IF;
END $$;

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
    IN p_is_active BOOLEAN,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_ledger_id INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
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
        company_id,customer_id,billing_address,shipping_address,
        city,pin_code,state_id,state_name,state_code,gstin_uin,pan_no,mobile_no,email)
    VALUES(
        p_company_id,p_customer_id,p_address,p_address,
        NULLIF(btrim(p_city),''),NULLIF(btrim(p_pin_code),''),
        COALESCE(
            (SELECT state_id FROM tbl_state_master WHERE state_code=NULLIF(btrim(p_state_code),'')),
            (SELECT state_id FROM tbl_state_master WHERE lower(state_name)=lower(NULLIF(btrim(p_state_name),'')))),
        NULLIF(btrim(p_state_name),''),
        NULLIF(btrim(p_state_code),''),NULLIF(btrim(p_gstin),''),NULLIF(btrim(p_pan),''),
        NULLIF(btrim(p_mobile),''),NULLIF(btrim(p_email),''))
    ON CONFLICT(customer_id) DO UPDATE SET
        billing_address=EXCLUDED.billing_address,
        shipping_address=EXCLUDED.shipping_address,
        city=EXCLUDED.city,
        pin_code=EXCLUDED.pin_code,
        state_id=EXCLUDED.state_id,
        state_name=EXCLUDED.state_name,
        state_code=EXCLUDED.state_code,
        gstin_uin=EXCLUDED.gstin_uin,
        pan_no=EXCLUDED.pan_no,
        mobile_no=EXCLUDED.mobile_no,
        email=EXCLUDED.email;
END $$;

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
        company_id,vendor_id,address,city,pin_code,state_id,state_name,state_code,
        gstin_uin,pan_no,mobile_no,email,bank_name,account_no,ifsc_code,upi_id,credit_days)
    VALUES(
        p_company_id,p_vendor_id,p_address,
        NULLIF(btrim(p_city),''),NULLIF(btrim(p_pin_code),''),
        COALESCE(
            (SELECT state_id FROM tbl_state_master WHERE state_code=NULLIF(btrim(p_state_code),'')),
            (SELECT state_id FROM tbl_state_master WHERE lower(state_name)=lower(NULLIF(btrim(p_state_name),'')))),
        NULLIF(btrim(p_state_name),''),
        NULLIF(btrim(p_state_code),''),NULLIF(btrim(p_gstin),''),NULLIF(btrim(p_pan),''),
        NULLIF(btrim(p_mobile),''),NULLIF(btrim(p_email),''),NULLIF(btrim(p_bank_name),''),
        NULLIF(btrim(p_account_no),''),NULLIF(btrim(p_ifsc),''),NULLIF(btrim(p_upi),''),
        COALESCE(p_credit_days,0))
    ON CONFLICT(vendor_id) DO UPDATE SET
        address=EXCLUDED.address,
        city=EXCLUDED.city,
        pin_code=EXCLUDED.pin_code,
        state_id=EXCLUDED.state_id,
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
        credit_days=EXCLUDED.credit_days;
END $$;

DROP PROCEDURE IF EXISTS usp_item_upd(
    INT,INT,INT,TEXT,TEXT,TEXT,TEXT,TEXT,TEXT,NUMERIC,INT,NUMERIC,NUMERIC,NUMERIC,NUMERIC,BOOLEAN,TEXT,INT,INT);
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
    IN p_subcategory_id INT DEFAULT NULL,
    IN p_gst_nature TEXT DEFAULT 'TAXABLE')
LANGUAGE plpgsql AS $$
DECLARE
    v_existing_type TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name)='' THEN RAISE EXCEPTION 'Item name is required'; END IF;
    IF p_primary_unit IS NULL OR btrim(p_primary_unit)='' THEN RAISE EXCEPTION 'Primary unit is required'; END IF;
    IF p_purchase_rate<0 OR p_sale_rate<0 THEN RAISE EXCEPTION 'Rates cannot be negative'; END IF;
    IF p_opening_stock<0 OR p_reorder_level<0 THEN RAISE EXCEPTION 'Stock levels cannot be negative'; END IF;
    IF p_conversion IS NOT NULL AND p_conversion<=0 THEN RAISE EXCEPTION 'Conversion factor must be positive'; END IF;
    IF p_item_type NOT IN ('PRODUCT','RAW_MATERIAL') THEN RAISE EXCEPTION 'Item type must be PRODUCT or RAW_MATERIAL'; END IF;
    IF p_gst_nature NOT IN ('TAXABLE','EXEMPT','NIL','NON_GST') THEN
        RAISE EXCEPTION 'Choose a valid GST nature';
    END IF;
    IF p_gst_nature = 'TAXABLE' AND p_tax_rate_id IS NULL THEN
        SELECT tax_rate_id INTO p_tax_rate_id
          FROM acc_tax_rate_master
         WHERE company_id=p_company_id AND tax_type_label='GST 0%' AND is_active
         ORDER BY tax_rate_id LIMIT 1;
        IF p_tax_rate_id IS NULL THEN RAISE EXCEPTION 'An active GST zero-percent slab is required'; END IF;
    ELSIF p_gst_nature <> 'TAXABLE' THEN
        p_tax_rate_id := NULL;
    END IF;
    IF p_tax_rate_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM acc_tax_rate_master WHERE tax_rate_id=p_tax_rate_id AND company_id=p_company_id
    ) THEN RAISE EXCEPTION 'Tax rate not found'; END IF;
    IF p_item_id IS NOT NULL THEN
        SELECT item_type INTO v_existing_type
          FROM tbl_item_master
         WHERE item_id=p_item_id AND company_id=p_company_id
         FOR UPDATE;
        IF v_existing_type IS NULL THEN RAISE EXCEPTION 'Item not found'; END IF;
        IF v_existing_type <> p_item_type THEN
            RAISE EXCEPTION 'Item type cannot be changed after creation';
        END IF;
    END IF;
    IF p_category_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_item_category
         WHERE category_id=p_category_id AND company_id=p_company_id
           AND (is_active OR (p_item_id IS NOT NULL AND EXISTS (
               SELECT 1 FROM tbl_item_master
                WHERE item_id=p_item_id AND company_id=p_company_id AND category_id=p_category_id)))
    ) THEN RAISE EXCEPTION 'Category not found or inactive'; END IF;
    IF p_subcategory_id IS NOT NULL AND (
        p_category_id IS NULL OR NOT EXISTS (
            SELECT 1 FROM tbl_item_subcategory
             WHERE subcategory_id=p_subcategory_id AND category_id=p_category_id
               AND company_id=p_company_id
               AND (is_active OR (p_item_id IS NOT NULL AND EXISTS (
                   SELECT 1 FROM tbl_item_master
                    WHERE item_id=p_item_id AND company_id=p_company_id
                      AND category_id=p_category_id AND subcategory_id=p_subcategory_id)))
        )
    ) THEN RAISE EXCEPTION 'Subcategory must belong to the selected category'; END IF;

    IF p_item_id IS NULL THEN
        INSERT INTO tbl_item_master(
            company_id,item_name,item_description,item_type,category_id,subcategory_id,hsn_sac_code,
            primary_unit,secondary_unit,conversion_factor,tax_rate_id,gst_nature,
            purchase_rate,sale_rate,opening_stock,reorder_level,is_active)
        VALUES(p_company_id,btrim(p_name),NULLIF(btrim(p_description),''),
               p_item_type,p_category_id,p_subcategory_id,
               NULLIF(btrim(p_hsn),''),btrim(p_primary_unit),NULLIF(btrim(p_secondary_unit),''),
               p_conversion,p_tax_rate_id,p_gst_nature,p_purchase_rate,p_sale_rate,p_opening_stock,p_reorder_level,p_is_active)
        RETURNING item_id INTO p_item_id;
    ELSE
        UPDATE tbl_item_master
           SET item_name=btrim(p_name),item_description=NULLIF(btrim(p_description),''),
               category_id=p_category_id,subcategory_id=p_subcategory_id,
               hsn_sac_code=NULLIF(btrim(p_hsn),''),
               primary_unit=btrim(p_primary_unit),secondary_unit=NULLIF(btrim(p_secondary_unit),''),
               conversion_factor=p_conversion,tax_rate_id=p_tax_rate_id,gst_nature=p_gst_nature,
               purchase_rate=p_purchase_rate,sale_rate=p_sale_rate,
               opening_stock=p_opening_stock,reorder_level=p_reorder_level,is_active=p_is_active
         WHERE item_id=p_item_id AND company_id=p_company_id AND item_type=p_item_type
        RETURNING item_id INTO p_item_id;
        IF p_item_id IS NULL THEN RAISE EXCEPTION 'Item not found'; END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_opening_stock_ins(
    INOUT p_stock_tran_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_item_id    INT,
    IN    p_as_on      DATE,
    IN    p_qty        NUMERIC,
    IN    p_rate       NUMERIC DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_bcode TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    IF p_qty IS NULL OR p_qty < 0 THEN RAISE EXCEPTION 'Opening stock cannot be negative'; END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_item_master WHERE item_id = p_item_id AND company_id = p_company_id) THEN
        RAISE EXCEPTION 'Item % not found for company %', p_item_id, p_company_id;
    END IF;

    DELETE FROM tbl_stock_tran
     WHERE company_id = p_company_id AND item_id = p_item_id
       AND tran_type = 'OPENING' AND bcode = v_bcode;

    IF EXISTS (
        SELECT 1 FROM information_schema.columns
         WHERE table_schema='public' AND table_name='tbl_stock_tran'
           AND column_name='cost_rate')
    THEN
        INSERT INTO tbl_stock_tran (
            company_id,bcode,item_id,tran_date,tran_type,qty,rate,cost_rate,cost_value)
        VALUES (
            p_company_id,v_bcode,p_item_id,p_as_on,'OPENING',p_qty,p_rate,
            COALESCE(p_rate,0),ROUND(COALESCE(p_qty,0)*COALESCE(p_rate,0),2))
        RETURNING stock_tran_id INTO p_stock_tran_id;
    ELSE
        INSERT INTO tbl_stock_tran (
            company_id,bcode,item_id,tran_date,tran_type,qty,rate)
        VALUES (
            p_company_id,v_bcode,p_item_id,p_as_on,'OPENING',p_qty,p_rate)
        RETURNING stock_tran_id INTO p_stock_tran_id;
    END IF;

    UPDATE tbl_item_master SET opening_stock=p_qty
     WHERE item_id=p_item_id AND company_id=p_company_id;
END $$;

CREATE OR REPLACE PROCEDURE usp_fy_close(
    IN p_company_id INT,
    IN p_user_id    INT,
    IN p_fy_id      INT)
LANGUAGE plpgsql AS $$
DECLARE v_start DATE; v_end DATE; v_dr NUMERIC; v_cr NUMERIC;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    SELECT start_date, end_date INTO v_start, v_end FROM acc_financial_year
     WHERE fy_id = p_fy_id AND company_id = p_company_id;
    IF NOT FOUND THEN RAISE EXCEPTION 'FY % not found', p_fy_id; END IF;

    IF EXISTS (SELECT 1 FROM tbl_voucher_master
                WHERE fy_id = p_fy_id AND voucher_status = 'DRAFT') THEN
        RAISE EXCEPTION 'Draft vouchers exist in FY %, post or cancel them first', p_fy_id;
    END IF;

    SELECT COALESCE(SUM(CASE WHEN dr_cr='Dr' THEN amount END),0),
           COALESCE(SUM(CASE WHEN dr_cr='Cr' THEN amount END),0)
      INTO v_dr, v_cr
      FROM wacc_tran WHERE company_id = p_company_id AND tran_date BETWEEN v_start AND v_end;
    IF v_dr <> v_cr THEN
        RAISE EXCEPTION 'Cannot close FY: Dr % does not equal Cr %', v_dr, v_cr;
    END IF;

    UPDATE acc_financial_year SET is_closed = TRUE WHERE fy_id = p_fy_id;
END $$;

-- ---------------------------------------------------------------------
-- COMPANY SETUP AND FINANCIAL YEAR MANAGEMENT
-- ---------------------------------------------------------------------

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
           business_type_label = NULLIF(btrim(p_business_type_label), '')
     WHERE company_id = p_company_id AND is_active;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Active company % not found', p_company_id;
    END IF;

    INSERT INTO tbl_company_details (
        company_id, gstin_uin, pan_no, state_id, state_name, state_code,
        authorised_signatory_name, invoice_footer_note
    )
    VALUES (
        p_company_id, NULLIF(btrim(p_gstin_uin), ''), NULLIF(btrim(p_pan_no), ''),
        COALESCE(
            (SELECT state_id FROM tbl_state_master WHERE state_code = NULLIF(btrim(p_state_code), '')),
            (SELECT state_id FROM tbl_state_master WHERE lower(state_name) = lower(NULLIF(btrim(p_state_name), '')))),
        NULLIF(btrim(p_state_name), ''), NULLIF(btrim(p_state_code), ''),
        NULLIF(btrim(p_authorised_signatory_name), ''),
        NULLIF(btrim(p_invoice_footer_note), '')
    )
    ON CONFLICT (company_id) DO UPDATE SET
        gstin_uin = EXCLUDED.gstin_uin,
        pan_no = EXCLUDED.pan_no,
        state_id = EXCLUDED.state_id,
        state_name = EXCLUDED.state_name,
        state_code = EXCLUDED.state_code,
        authorised_signatory_name = EXCLUDED.authorised_signatory_name,
        invoice_footer_note = EXCLUDED.invoice_footer_note;
END $$;

CREATE OR REPLACE PROCEDURE usp_fy_ins(
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_fy_label TEXT,
    IN p_start_date DATE,
    IN p_end_date DATE)
LANGUAGE plpgsql AS $$
DECLARE
    v_fy_id INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);

    IF p_fy_label IS NULL OR btrim(p_fy_label) = '' THEN
        RAISE EXCEPTION 'Financial year label is required';
    END IF;
    IF p_start_date IS NULL OR p_end_date IS NULL OR p_end_date <= p_start_date THEN
        RAISE EXCEPTION 'Financial year end date must be after its start date';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;
    IF EXISTS (
        SELECT 1 FROM acc_financial_year
         WHERE company_id = p_company_id
           AND start_date <= p_end_date AND end_date >= p_start_date
    ) THEN
        RAISE EXCEPTION 'Financial year dates overlap an existing year for company %', p_company_id;
    END IF;

    INSERT INTO acc_financial_year (company_id, fy_label, start_date, end_date)
    VALUES (p_company_id, btrim(p_fy_label), p_start_date, p_end_date)
    RETURNING fy_id INTO v_fy_id;

    INSERT INTO tbl_code_sequence (company_id, fy_id, voucher_type, prefix)
    SELECT p_company_id, v_fy_id, t.voucher_type, t.prefix
      FROM (VALUES
        ('SALE','SL/'), ('PURCHASE','PU/'), ('RECEIPT','RC/'), ('PAYMENT','PM/'),
        ('CONTRA','CT/'), ('JOURNAL','JV/'), ('VEHICLE_TRIP','VT/'), ('LOAN_EMI','LE/')
      ) AS t(voucher_type, prefix);

    INSERT INTO tbl_code_sequence (company_id, fy_id, entity_code, voucher_type, prefix)
    SELECT p_company_id, v_fy_id, t.entity_code, 'CODE_' || t.entity_code, t.entity_code || '-'
      FROM (VALUES ('PTR'), ('DST'), ('VND'), ('EMP'), ('STK')) AS t(entity_code);

    UPDATE tbl_company_profile
       SET financial_year_label = btrim(p_fy_label)
     WHERE company_id = p_company_id;
END $$;

-- ---------------------------------------------------------------------
-- USERS, MENUS AND PERMISSIONS
-- ---------------------------------------------------------------------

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
        company_id, user_id, menu_id,
        can_add, can_update, can_delete, can_export, can_approve
    )
    SELECT p_company_id, p_user_id, m.menu_id,
           FALSE, FALSE, FALSE, FALSE, FALSE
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
               SET password_text = EXCLUDED.password_text,
               updated_at = now();
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_password_upd(
    IN p_company_id INT,
    IN p_actor_user_id INT,
    IN p_user_id INT,
    IN p_password TEXT)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_actor_user_id::TEXT, TRUE);
    IF p_password IS NULL OR length(p_password) < 4 THEN
        RAISE EXCEPTION 'Password must contain at least 4 characters';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_actor_user_id AND company_id = p_company_id
           AND is_active AND NOT islock
    ) THEN
        RAISE EXCEPTION 'Active actor does not belong to company';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_user_master
         WHERE user_id = p_user_id AND company_id = p_company_id
    ) THEN
        RAISE EXCEPTION 'User not found for company';
    END IF;

    INSERT INTO pass_master (user_id, password_text)
    VALUES (p_user_id, p_password)
    ON CONFLICT (user_id) DO UPDATE
       SET password_text = EXCLUDED.password_text,
           updated_at = now();
END $$;

CREATE OR REPLACE PROCEDURE usp_user_permissions_upd(
    IN p_company_id INT,
    IN p_actor_user_id INT,
    IN p_user_id INT,
    IN p_permissions JSONB)
LANGUAGE plpgsql AS $$
DECLARE
    v_permission JSONB;
    v_menu_id INT;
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
    IF p_permissions IS NULL OR jsonb_typeof(p_permissions) <> 'array' THEN
        RAISE EXCEPTION 'Permissions must be a JSON array';
    END IF;

    DELETE FROM tbl_menupermission
     WHERE company_id = p_company_id AND user_id = p_user_id;
    DELETE FROM tbl_user_accesstype_master
     WHERE company_id = p_company_id AND user_id = p_user_id;

    FOR v_permission IN
        SELECT value FROM jsonb_array_elements(p_permissions)
    LOOP
        v_menu_id := (v_permission->>'menuId')::INT;
        IF NOT EXISTS (
            SELECT 1 FROM tbl_manu
             WHERE menu_id = v_menu_id AND NOT islock
        ) THEN
            RAISE EXCEPTION 'Menu % is invalid or locked', v_menu_id;
        END IF;

        INSERT INTO tbl_menupermission (
            company_id, user_id, menu_id, can_view
        )
        VALUES (
            p_company_id, p_user_id, v_menu_id,
            COALESCE((v_permission->>'canView')::BOOLEAN, FALSE)
        );

        INSERT INTO tbl_user_accesstype_master (
            company_id, user_id, menu_id,
            can_add, can_update, can_delete, can_export, can_approve
        )
        VALUES (
            p_company_id, p_user_id, v_menu_id,
            COALESCE((v_permission->>'canAdd')::BOOLEAN, FALSE),
            COALESCE((v_permission->>'canUpdate')::BOOLEAN, FALSE),
            COALESCE((v_permission->>'canDelete')::BOOLEAN, FALSE),
            COALESCE((v_permission->>'canExport')::BOOLEAN, FALSE),
            COALESCE((v_permission->>'canApprove')::BOOLEAN, FALSE)
        );
    END LOOP;
END $$;

-- ---------------------------------------------------------------------
-- MASTER PROCEDURES
-- ---------------------------------------------------------------------

CREATE OR REPLACE PROCEDURE usp_ledger_upd(
    INOUT p_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_group_id INT,
    IN p_opening NUMERIC DEFAULT 0,
    IN p_opening_type TEXT DEFAULT 'Dr',
    IN p_is_active BOOLEAN DEFAULT TRUE,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    IF p_name IS NULL OR btrim(p_name)='' THEN RAISE EXCEPTION 'Ledger name is required'; END IF;
    IF p_opening < 0 THEN RAISE EXCEPTION 'Opening balance cannot be negative'; END IF;
    IF p_opening_type NOT IN ('Dr','Cr') THEN RAISE EXCEPTION 'Invalid opening balance type'; END IF;
    IF NOT EXISTS (SELECT 1 FROM acc_account_group WHERE group_id=p_group_id AND company_id=p_company_id) THEN
        RAISE EXCEPTION 'Account group not found';
    END IF;
    IF p_id IS NULL THEN
        INSERT INTO acc_ledger(company_id,ledger_name,group_id,opening_balance,opening_balance_type,is_active)
        VALUES(p_company_id,btrim(p_name),p_group_id,p_opening,p_opening_type,p_is_active)
        RETURNING ledger_id INTO p_id;
    ELSE
        UPDATE acc_ledger SET ledger_name=btrim(p_name),group_id=p_group_id,
                              opening_balance=p_opening,opening_balance_type=p_opening_type,is_active=p_is_active
         WHERE ledger_id=p_id AND company_id=p_company_id AND NOT is_system
        RETURNING ledger_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Ledger not found or is system protected'; END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_cost_center_upd(
    INOUT p_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_parent_id INT DEFAULT NULL,
    IN p_is_active BOOLEAN DEFAULT TRUE)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name) = '' THEN RAISE EXCEPTION 'Cost centre name is required'; END IF;
    IF p_parent_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM acc_cost_center WHERE cost_center_id=p_parent_id AND company_id=p_company_id
    ) THEN RAISE EXCEPTION 'Parent cost centre not found'; END IF;

    IF p_id IS NULL THEN
        INSERT INTO acc_cost_center(company_id, center_name, parent_cost_center_id, is_active)
        VALUES(p_company_id,btrim(p_name),p_parent_id,p_is_active)
        RETURNING cost_center_id INTO p_id;
    ELSE
        UPDATE acc_cost_center SET center_name=btrim(p_name), parent_cost_center_id=p_parent_id,
                                   is_active=p_is_active
         WHERE cost_center_id=p_id AND company_id=p_company_id
        RETURNING cost_center_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Cost centre not found'; END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_tax_rate_upd(
    INOUT p_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_label TEXT,
    IN p_gst NUMERIC,
    IN p_cgst NUMERIC,
    IN p_sgst NUMERIC,
    IN p_igst NUMERIC,
    IN p_is_active BOOLEAN DEFAULT TRUE)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_label IS NULL OR btrim(p_label)='' THEN RAISE EXCEPTION 'Tax label is required'; END IF;
    IF p_gst < 0 OR p_cgst < 0 OR p_sgst < 0 OR p_igst < 0 THEN RAISE EXCEPTION 'Tax rates cannot be negative'; END IF;
    IF p_cgst+p_sgst <> p_gst OR (p_igst<>p_gst AND p_igst<>0) THEN
        RAISE EXCEPTION 'GST split is invalid';
    END IF;
    IF p_id IS NULL THEN
        INSERT INTO acc_tax_rate_master(company_id,tax_type_label,gst_rate,cgst_rate,sgst_rate,igst_rate,is_active)
        VALUES(p_company_id,btrim(p_label),p_gst,p_cgst,p_sgst,p_igst,p_is_active)
        RETURNING tax_rate_id INTO p_id;
    ELSE
        UPDATE acc_tax_rate_master SET tax_type_label=btrim(p_label),gst_rate=p_gst,cgst_rate=p_cgst,
                                       sgst_rate=p_sgst,igst_rate=p_igst,is_active=p_is_active
         WHERE tax_rate_id=p_id AND company_id=p_company_id
        RETURNING tax_rate_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Tax rate not found'; END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_payment_mode_upd(
    INOUT p_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_name TEXT,
    IN p_ledger_id INT,
    IN p_display_order INT DEFAULT 0,
    IN p_is_active BOOLEAN DEFAULT TRUE)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_name IS NULL OR btrim(p_name)='' THEN RAISE EXCEPTION 'Payment mode name is required'; END IF;
    IF NOT EXISTS (SELECT 1 FROM acc_ledger WHERE ledger_id=p_ledger_id AND company_id=p_company_id) THEN
        RAISE EXCEPTION 'Ledger not found';
    END IF;
    IF p_id IS NULL THEN
        INSERT INTO tbl_payment_mode(company_id,mode_name,linked_ledger_id,is_active,display_order)
        VALUES(p_company_id,btrim(p_name),p_ledger_id,p_is_active,GREATEST(p_display_order,0))
        RETURNING mode_id INTO p_id;
    ELSE
        UPDATE tbl_payment_mode SET mode_name=btrim(p_name),linked_ledger_id=p_ledger_id,
                                    is_active=p_is_active,display_order=GREATEST(p_display_order,0)
         WHERE mode_id=p_id AND company_id=p_company_id
        RETURNING mode_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Payment mode not found'; END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_bank_upd(
    INOUT p_id INT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_bank_name TEXT,
    IN p_branch_name TEXT,
    IN p_account_no TEXT,
    IN p_ifsc TEXT,
    IN p_upi TEXT,
    IN p_account_type TEXT,
    IN p_linked_ledger_id INT,
    IN p_is_default BOOLEAN DEFAULT FALSE,
    IN p_is_active BOOLEAN DEFAULT TRUE,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_ledger_company INT; v_bcode TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    IF p_bank_name IS NULL OR btrim(p_bank_name)='' THEN RAISE EXCEPTION 'Bank name is required'; END IF;
    SELECT company_id INTO v_ledger_company
      FROM acc_ledger
     WHERE ledger_id=p_linked_ledger_id AND bcode=v_bcode;
    IF v_ledger_company IS NULL OR v_ledger_company<>p_company_id THEN RAISE EXCEPTION 'Linked ledger not found'; END IF;

    IF p_is_default THEN
        UPDATE acc_company_bank
           SET is_default=FALSE
         WHERE company_id=p_company_id AND bcode=v_bcode;
    END IF;
    IF p_id IS NULL THEN
        INSERT INTO acc_company_bank(company_id,bank_name,branch_name,account_no,ifsc_code,upi_id,
                                     bank_account_type,linked_ledger_id,is_default,is_active)
        VALUES(p_company_id,btrim(p_bank_name),NULLIF(btrim(p_branch_name),''),
               NULLIF(btrim(p_account_no),''),NULLIF(btrim(p_ifsc),''),
               NULLIF(btrim(p_upi),''),p_account_type,p_linked_ledger_id,p_is_default,p_is_active)
        RETURNING account_id INTO p_id;
    ELSE
        UPDATE acc_company_bank SET bank_name=btrim(p_bank_name),branch_name=NULLIF(btrim(p_branch_name),''),
            account_no=NULLIF(btrim(p_account_no),''),ifsc_code=NULLIF(btrim(p_ifsc),''),
            upi_id=NULLIF(btrim(p_upi),''),bank_account_type=p_account_type,
            linked_ledger_id=p_linked_ledger_id,is_default=p_is_default,is_active=p_is_active
         WHERE account_id=p_id AND company_id=p_company_id
        RETURNING account_id INTO p_id;
        IF p_id IS NULL THEN RAISE EXCEPTION 'Bank account not found'; END IF;
    END IF;
END $$;

-- ---------------------------------------------------------------------
-- PART 2 : TRANSACTION PROCEDURES
-- ---------------------------------------------------------------------

-- Sales and purchase bills: GST, stock movement, dispatch and e-Way data.
DROP PROCEDURE IF EXISTS usp_bill_core(
    BIGINT,INT,INT,TEXT,DATE,INT,JSONB,TEXT,INT,INT,INT,INT,NUMERIC,INT,TEXT,DATE,JSONB,TEXT,JSONB);
CREATE OR REPLACE PROCEDURE usp_bill_core(
    INOUT p_voucher_id      BIGINT,
    IN    p_company_id      INT,
    IN    p_user_id         INT,
    IN    p_bill_type       TEXT,
    IN    p_voucher_date    DATE,
    IN    p_party_id        INT,
    IN    p_items           JSONB,
    IN    p_sub_type        TEXT DEFAULT 'BILL_OF_SUPPLY',
    IN    p_consignee_id    INT DEFAULT NULL,
    IN    p_payment_mode_id INT DEFAULT NULL,
    IN    p_bank_account_id INT DEFAULT NULL,
    IN    p_vehicle_id      INT DEFAULT NULL,
    IN    p_manual_round_off NUMERIC DEFAULT NULL,
    IN    p_cost_center_id  INT DEFAULT NULL,
    IN    p_reference_no    TEXT DEFAULT NULL,
    IN    p_reference_date  DATE DEFAULT NULL,
    IN    p_dispatch        JSONB DEFAULT NULL,
    IN    p_narration       TEXT DEFAULT NULL,
    IN    p_payment_splits  JSONB DEFAULT NULL,
    IN    p_original_voucher_id BIGINT DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_fy INT; v_voucher_no TEXT;
    v_negative_after BOOLEAN := FALSE;
    v_party_ledger INT; v_party_state_code TEXT; v_party_state_name TEXT;
    v_company_state TEXT; v_is_igst BOOLEAN := FALSE;
    v_is_sale BOOLEAN := (p_bill_type IN ('SALE','SALE_RETURN'));
    v_is_return BOOLEAN := (p_bill_type IN ('SALE_RETURN','PURCHASE_RETURN'));
    v_original_line RECORD; v_returned_qty NUMERIC; v_original_balance_due NUMERIC;
    el RECORD; v_item RECORD;
    v_qty NUMERIC; v_rate NUMERIC; v_disc NUMERIC; v_disc_percent NUMERIC; v_taxable NUMERIC;
    v_cost_rate NUMERIC(14,4);
    v_line_gst_nature TEXT;
    v_cgst_r NUMERIC; v_sgst_r NUMERIC; v_igst_r NUMERIC;
    v_cgst NUMERIC; v_sgst NUMERIC; v_igst NUMERIC;
    v_line BIGINT;
    t_taxable NUMERIC := 0; t_cgst NUMERIC := 0; t_sgst NUMERIC := 0; t_igst NUMERIC := 0;
    v_gross NUMERIC; v_grand NUMERIC; v_roff NUMERIC;
    v_split RECORD; v_split_mode_type TEXT; v_settlement_ledger INT;
    v_split_amount NUMERIC; v_paid_total NUMERIC := 0; v_credit_total NUMERIC := 0;
    v_credit_mode_id INT;
    v_enable_gst BOOLEAN := TRUE;
    v_gst_registration_type TEXT := 'REGULAR';
    v_bcode TEXT;
    v_eway_bill_threshold NUMERIC := 50000;
BEGIN
    IF p_bill_type NOT IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN
        RAISE EXCEPTION 'Invalid bill type %', p_bill_type;
    END IF;
    IF p_items IS NULL OR jsonb_array_length(p_items) = 0 THEN
        RAISE EXCEPTION 'Bill has no items';
    END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    v_fy := fn_get_fy_id(p_company_id, p_voucher_date);
    IF v_is_return THEN
        IF p_original_voucher_id IS NULL OR p_original_voucher_id <= 0 THEN
            RAISE EXCEPTION 'Select the original bill for a return';
        END IF;
        IF (p_bill_type='SALE_RETURN' AND p_sub_type<>'CREDIT_NOTE') OR
           (p_bill_type='PURCHASE_RETURN' AND p_sub_type<>'DEBIT_NOTE') THEN
            RAISE EXCEPTION 'Choose the matching credit/debit note subtype';
        END IF;
        SELECT original.balance_due INTO v_original_balance_due
          FROM tbl_voucher_master original
         WHERE original.company_id=p_company_id
           AND original.voucher_id=p_original_voucher_id
           AND original.bcode=v_bcode
           AND original.voucher_type=CASE WHEN v_is_sale THEN 'SALE' ELSE 'PURCHASE' END
           AND original.voucher_status='POSTED'
           AND (CASE WHEN v_is_sale THEN original.customer_id ELSE original.vendor_id END)=p_party_id
         FOR UPDATE;
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Original posted bill not found for this party';
        END IF;
        IF EXISTS (
            SELECT item->>'item_id' FROM jsonb_array_elements(p_items) AS entries(item)
             GROUP BY item->>'item_id' HAVING count(*)>1
        ) THEN
            RAISE EXCEPTION 'A return can contain each item only once';
        END IF;
        SELECT original.is_interstate INTO v_is_igst
          FROM tbl_voucher_master original
         WHERE original.voucher_id=p_original_voucher_id;
    ELSIF p_original_voucher_id IS NOT NULL THEN
        RAISE EXCEPTION 'An original bill is only valid for a return';
    END IF;

    -- Party resolution
    IF v_is_sale THEN
        SELECT m.linked_ledger_id, d.state_name, d.state_code
          INTO v_party_ledger, v_party_state_name, v_party_state_code
          FROM tbl_customer_master m
          LEFT JOIN tbl_customer_details d ON d.customer_id = m.customer_id
         WHERE m.customer_id = p_party_id AND m.company_id = p_company_id AND m.is_active;
    ELSE
        SELECT m.linked_ledger_id, d.state_name, d.state_code
          INTO v_party_ledger, v_party_state_name, v_party_state_code
          FROM tbl_vendor_master m
          LEFT JOIN tbl_vendor_details d ON d.vendor_id = m.vendor_id
         WHERE m.vendor_id = p_party_id AND m.company_id = p_company_id AND m.is_active;
    END IF;
    IF v_party_ledger IS NULL THEN
        RAISE EXCEPTION 'Active % party % not found', p_bill_type, p_party_id;
    END IF;

    SELECT state_code INTO v_company_state FROM tbl_company_details WHERE company_id = p_company_id;
    SELECT COALESCE(d.enable_gst, TRUE),
           COALESCE(d.gst_registration_type, 'REGULAR'),
           COALESCE(d.eway_bill_threshold, 50000)
      INTO v_enable_gst, v_gst_registration_type, v_eway_bill_threshold
      FROM tbl_company_profile c
      LEFT JOIN tbl_company_details d ON d.company_id = c.company_id
     WHERE c.company_id = p_company_id;
    v_is_igst := v_party_state_code IS NOT NULL AND v_company_state IS NOT NULL
                 AND v_party_state_code <> v_company_state;
    IF v_is_return THEN
        SELECT original.is_interstate INTO v_is_igst
          FROM tbl_voucher_master original
         WHERE original.voucher_id=p_original_voucher_id;
    ELSE
        IF v_gst_registration_type <> 'REGULAR' OR NOT EXISTS (
            SELECT 1
              FROM jsonb_array_elements(p_items) AS entries(item)
              JOIN tbl_item_master i
                ON i.item_id = (entries.item->>'item_id')::INT
               AND i.company_id = p_company_id
             WHERE i.gst_nature = 'TAXABLE'
        ) THEN
            p_sub_type := 'BILL_OF_SUPPLY';
        ELSE
            p_sub_type := 'TAX_INVOICE';
        END IF;
    END IF;

    -- Header
    v_voucher_no := fn_get_next_voucher_no(
        p_company_id, v_fy,
        CASE WHEN p_bill_type='SALE_RETURN' THEN 'SALE'
             WHEN p_bill_type='PURCHASE_RETURN' THEN 'PURCHASE'
             ELSE p_bill_type END);
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_sub_type,
        voucher_date, voucher_status, party_type, customer_id, vendor_id, consignee_customer_id,
        payment_mode_id, bank_account_id, vehicle_id, reference_no, reference_date,
        place_of_supply, narration, created_by, original_voucher_id, is_interstate)
    VALUES (p_company_id, v_fy, v_voucher_no, p_bill_type, p_sub_type, p_voucher_date, 'DRAFT',
        CASE WHEN v_is_sale THEN 'CUSTOMER' ELSE 'VENDOR' END,
        CASE WHEN v_is_sale THEN p_party_id END,
        CASE WHEN NOT v_is_sale THEN p_party_id END,
        p_consignee_id, p_payment_mode_id, p_bank_account_id, p_vehicle_id,
        p_reference_no, p_reference_date, v_party_state_name, p_narration, p_user_id,
        p_original_voucher_id, v_is_igst)
    RETURNING voucher_id INTO p_voucher_id;
    IF v_is_return THEN
        UPDATE tbl_voucher_master
           SET is_interstate=v_is_igst,
               place_of_supply=(SELECT original.place_of_supply
                                  FROM tbl_voucher_master original
                                 WHERE original.voucher_id=p_original_voucher_id)
         WHERE company_id=p_company_id AND voucher_id=p_voucher_id;
    END IF;

    -- Lines
    FOR el IN
        SELECT x.val AS j, x.ord AS n
          FROM jsonb_array_elements(p_items) WITH ORDINALITY AS x(val, ord)
    LOOP
        SELECT i.item_id, i.item_name, COALESCE(c.category_name, 'Uncategorised') AS category_name,
               i.primary_unit, i.sale_rate, i.purchase_rate,
               i.gst_nature,
               COALESCE(t.cgst_rate, 0) AS cgst_rate,
               COALESCE(t.sgst_rate, 0) AS sgst_rate,
               COALESCE(t.igst_rate, 0) AS igst_rate
          INTO v_item
          FROM tbl_item_master i
          LEFT JOIN tbl_item_category c
            ON c.company_id = i.company_id AND c.category_id = i.category_id
          LEFT JOIN acc_tax_rate_master t
            ON t.tax_rate_id = i.tax_rate_id AND t.company_id = i.company_id
         WHERE i.item_id = (el.j->>'item_id')::INT AND i.company_id = p_company_id
           AND (i.is_active OR v_is_return);
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Item % not found or inactive', el.j->>'item_id';
        END IF;

        v_qty := (el.j->>'qty_primary')::NUMERIC;
        IF v_qty IS NULL OR v_qty <= 0 THEN
            RAISE EXCEPTION 'Invalid quantity for item %', v_item.item_name;
        END IF;
        IF v_is_return THEN
            SELECT SUM(d.qty_primary) AS qty_primary,
                   SUM(d.rate*d.qty_primary)/NULLIF(SUM(d.qty_primary),0) AS rate,
                   SUM(d.discount_amount) AS discount_amount,
                   AVG(d.discount_percent) AS discount_percent,
                   AVG(COALESCE(d.rate_base,d.rate)) AS cost_rate,
                   AVG(d.cgst_rate) AS cgst_rate,AVG(d.sgst_rate) AS sgst_rate,
                   AVG(d.igst_rate) AS igst_rate,MIN(d.gst_nature) AS gst_nature
              INTO v_original_line
              FROM tbl_voucher_item_details d
             WHERE d.company_id=p_company_id AND d.voucher_id=p_original_voucher_id
               AND d.item_id=v_item.item_id;
            IF v_original_line.qty_primary IS NULL THEN
                RAISE EXCEPTION 'Item % was not on the original bill',v_item.item_name;
            END IF;
            SELECT COALESCE(SUM(d.qty_primary),0) INTO v_returned_qty
              FROM tbl_voucher_item_details d
              JOIN tbl_voucher_master returns ON returns.voucher_id=d.voucher_id
             WHERE returns.company_id=p_company_id
               AND returns.original_voucher_id=p_original_voucher_id
               AND returns.voucher_type=p_bill_type
               AND returns.voucher_status='POSTED'
               AND d.item_id=v_item.item_id;
            IF v_qty > v_original_line.qty_primary-v_returned_qty THEN
                RAISE EXCEPTION 'Return quantity exceeds the remaining quantity for %',v_item.item_name;
            END IF;
            v_rate := v_original_line.rate;
            v_disc := fn_get_round2(
                v_qty*v_original_line.discount_amount/v_original_line.qty_primary);
            v_disc_percent := v_original_line.discount_percent;
            v_cgst_r := v_original_line.cgst_rate;
            v_sgst_r := v_original_line.sgst_rate;
            v_igst_r := v_original_line.igst_rate;
            v_line_gst_nature := v_original_line.gst_nature;
        ELSE
            v_rate := COALESCE((el.j->>'rate')::NUMERIC,
                               CASE WHEN v_is_sale THEN v_item.sale_rate ELSE v_item.purchase_rate END);
            v_disc := COALESCE((el.j->>'discount_amount')::NUMERIC, 0);
            v_disc_percent := COALESCE((el.j->>'discount_percent')::NUMERIC, 0);
            v_line_gst_nature := v_item.gst_nature;
        END IF;
        IF v_disc < 0 OR v_disc > fn_get_round2(v_qty * v_rate) THEN
            RAISE EXCEPTION 'Discount cannot exceed quantity multiplied by rate';
        END IF;
        v_taxable := fn_get_round2(v_qty * v_rate - v_disc);
        IF v_is_sale THEN
            IF v_is_return THEN
                IF to_regprocedure('fn_item_avg_cost(integer,integer,text,date)') IS NOT NULL THEN
                    v_cost_rate := COALESCE(v_original_line.cost_rate,
                        fn_item_avg_cost(p_company_id,v_item.item_id,v_bcode,p_voucher_date));
                ELSE
                    v_cost_rate := COALESCE(v_original_line.cost_rate,v_original_line.rate);
                END IF;
            ELSE
                IF to_regprocedure('fn_item_avg_cost(integer,integer,text,date)') IS NOT NULL THEN
                    v_cost_rate := fn_item_avg_cost(p_company_id,v_item.item_id,v_bcode,p_voucher_date);
                ELSE
                    v_cost_rate := COALESCE(v_item.purchase_rate,0);
                END IF;
            END IF;
        ELSE
            IF v_is_return THEN
                v_cost_rate := COALESCE(v_original_line.cost_rate,
                    fn_get_round2(v_original_line.rate));
            ELSE
                v_cost_rate := CASE WHEN v_qty>0
                    THEN fn_get_round2(v_taxable/v_qty)
                    ELSE 0 END;
            END IF;
        END IF;

        IF NOT v_is_return AND
           (NOT v_enable_gst OR v_gst_registration_type = 'UNREGISTERED'
            OR v_item.gst_nature <> 'TAXABLE') THEN
            v_cgst_r := 0; v_sgst_r := 0; v_igst_r := 0;
        ELSIF NOT v_is_return AND v_is_igst THEN
            v_cgst_r := 0; v_sgst_r := 0; v_igst_r := v_item.igst_rate;
        ELSIF NOT v_is_return THEN
            v_cgst_r := v_item.cgst_rate; v_sgst_r := v_item.sgst_rate; v_igst_r := 0;
        END IF;
        v_cgst := fn_get_round2(v_taxable * v_cgst_r / 100);
        v_sgst := fn_get_round2(v_taxable * v_sgst_r / 100);
        v_igst := fn_get_round2(v_taxable * v_igst_r / 100);

        IF EXISTS (
            SELECT 1 FROM information_schema.columns
             WHERE table_schema='public' AND table_name='tbl_voucher_item_details'
               AND column_name='rate_base')
        THEN
            INSERT INTO tbl_voucher_item_details (company_id, voucher_id, item_id, sort_order,
                qty_primary, qty_secondary, rate, per_unit,
                discount_amount, discount_percent, rate_base, taxable_value, cgst_rate, cgst_amount, sgst_rate, sgst_amount,
                igst_rate, igst_amount, line_total, gst_nature)
            VALUES (p_company_id, p_voucher_id, v_item.item_id, el.n,
                v_qty, (el.j->>'qty_secondary')::NUMERIC,
                v_rate, COALESCE(el.j->>'per_unit', v_item.primary_unit),
                v_disc, COALESCE(v_disc_percent,0),
                COALESCE((el.j->>'rate_base')::NUMERIC, v_rate),
                v_taxable, v_cgst_r, v_cgst, v_sgst_r, v_sgst, v_igst_r, v_igst,
                v_taxable + v_cgst + v_sgst + v_igst, v_line_gst_nature)
            RETURNING line_id INTO v_line;
        ELSE
            INSERT INTO tbl_voucher_item_details (company_id, voucher_id, item_id, sort_order,
                qty_primary, qty_secondary, rate, per_unit,
                discount_amount, discount_percent, taxable_value, cgst_rate, cgst_amount, sgst_rate, sgst_amount,
                igst_rate, igst_amount, line_total, gst_nature)
            VALUES (p_company_id, p_voucher_id, v_item.item_id, el.n,
                v_qty, (el.j->>'qty_secondary')::NUMERIC,
                v_rate, COALESCE(el.j->>'per_unit', v_item.primary_unit),
                v_disc, COALESCE(v_disc_percent,0),
                v_taxable, v_cgst_r, v_cgst, v_sgst_r, v_sgst, v_igst_r, v_igst,
                v_taxable + v_cgst + v_sgst + v_igst, v_line_gst_nature)
            RETURNING line_id INTO v_line;
        END IF;

        -- Stock movement (OUT for sales, IN for purchases)
        IF EXISTS (
            SELECT 1 FROM information_schema.columns
             WHERE table_schema='public' AND table_name='tbl_stock_tran'
               AND column_name='cost_rate')
        THEN
            INSERT INTO tbl_stock_tran (company_id, item_id, voucher_id, line_id, tran_date,
                tran_type, qty, secondary_qty, rate, cost_rate, cost_value)
            VALUES (p_company_id, v_item.item_id, p_voucher_id, v_line, p_voucher_date,
                CASE WHEN v_is_sale <> v_is_return THEN 'OUT' ELSE 'IN' END,
                CASE WHEN v_is_sale <> v_is_return THEN -v_qty ELSE v_qty END,
                (el.j->>'qty_secondary')::NUMERIC
                    * CASE WHEN v_is_sale <> v_is_return THEN -1 ELSE 1 END,
                v_rate,v_cost_rate,ROUND(ABS(v_qty)*v_cost_rate,2));
        ELSE
            INSERT INTO tbl_stock_tran (company_id, bcode, item_id, voucher_id, line_id, tran_date,
                tran_type, qty, secondary_qty, rate)
            VALUES (p_company_id, v_bcode, v_item.item_id, p_voucher_id, v_line, p_voucher_date,
                CASE WHEN v_is_sale <> v_is_return THEN 'OUT' ELSE 'IN' END,
                CASE WHEN v_is_sale <> v_is_return THEN -v_qty ELSE v_qty END,
                (el.j->>'qty_secondary')::NUMERIC
                    * CASE WHEN v_is_sale <> v_is_return THEN -1 ELSE 1 END,
                v_rate);
        END IF;

        IF ((v_is_sale AND NOT v_is_return) OR (NOT v_is_sale AND v_is_return)) AND
           fn_get_stock_on(p_company_id, v_item.item_id, DATE '9999-12-31', v_bcode) < 0 THEN
           IF to_regprocedure('fn_format_pack(integer,integer,numeric)') IS NOT NULL THEN
               RAISE EXCEPTION 'Only % available',
                   fn_format_pack(p_company_id,v_item.item_id,
                       GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode),0));
           ELSE
               RAISE EXCEPTION 'Only % available',
                   GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode),0)::TEXT;
           END IF;
        END IF;
        IF ((v_is_sale AND NOT v_is_return) OR (NOT v_is_sale AND v_is_return)) AND
           to_regprocedure('fn_has_negative_stock_after(integer,integer,text,date)') IS NOT NULL THEN
           EXECUTE 'SELECT fn_has_negative_stock_after($1,$2,$3,$4)'
             INTO v_negative_after
             USING p_company_id,v_item.item_id,v_bcode,p_voucher_date;
           IF v_negative_after THEN
               IF to_regprocedure('fn_format_pack(integer,integer,numeric)') IS NOT NULL THEN
                   RAISE EXCEPTION 'Only % available',
                       fn_format_pack(p_company_id,v_item.item_id,
                           GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode),0));
               ELSE
                   RAISE EXCEPTION 'Only % available',
                       GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode),0)::TEXT;
               END IF;
           ELSE
               v_negative_after := FALSE;
           END IF;
        END IF;

        -- Income or expense posting per line, grouped by category
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            fn_get_system_ledger(p_company_id, CASE WHEN v_is_sale THEN 'SYS_SALES' ELSE 'SYS_PURCHASE' END),
            CASE WHEN v_is_sale <> v_is_return THEN 'Cr' ELSE 'Dr' END,
            v_taxable, COALESCE(v_item.category_name, 'Uncategorised'),
            p_cost_center_id, NULL, 'VOUCHER_LINE', v_item.item_name);

        t_taxable := t_taxable + v_taxable;
        t_cgst := t_cgst + v_cgst;
        t_sgst := t_sgst + v_sgst;
        t_igst := t_igst + v_igst;
    END LOOP;

    -- Tax postings
    IF t_cgst > 0 THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            fn_get_system_ledger(p_company_id, CASE WHEN v_is_sale THEN 'SYS_CGST_OUT' ELSE 'SYS_CGST_IN' END),
            CASE WHEN v_is_sale <> v_is_return THEN 'Cr' ELSE 'Dr' END, t_cgst, 'GST', p_cost_center_id, NULL, 'VOUCHER_LINE', 'CGST');
    END IF;
    IF t_sgst > 0 THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            fn_get_system_ledger(p_company_id, CASE WHEN v_is_sale THEN 'SYS_SGST_OUT' ELSE 'SYS_SGST_IN' END),
            CASE WHEN v_is_sale <> v_is_return THEN 'Cr' ELSE 'Dr' END, t_sgst, 'GST', p_cost_center_id, NULL, 'VOUCHER_LINE', 'SGST');
    END IF;
    IF t_igst > 0 THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            fn_get_system_ledger(p_company_id, CASE WHEN v_is_sale THEN 'SYS_IGST_OUT' ELSE 'SYS_IGST_IN' END),
            CASE WHEN v_is_sale <> v_is_return THEN 'Cr' ELSE 'Dr' END, t_igst, 'GST', p_cost_center_id, NULL, 'VOUCHER_LINE', 'IGST');
    END IF;

    -- Grand total and round-off. Default rounds to the nearest rupee.
    v_gross := t_taxable + t_cgst + t_sgst + t_igst;
    v_grand := CASE WHEN p_manual_round_off IS NULL
                    THEN fn_get_round2(round(v_gross))
                    ELSE fn_get_round2(v_gross + p_manual_round_off) END;
    v_roff  := fn_get_round2(v_grand - v_gross);

    IF to_regclass('tbl_voucher_payment_split') IS NULL THEN
        v_credit_total := v_grand;
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_party_ledger,
            CASE WHEN v_is_sale <> v_is_return THEN 'Dr' ELSE 'Cr' END,v_grand,NULL,
            p_cost_center_id,NULL,'VOUCHER_LINE',p_narration);
    ELSE
    IF p_payment_splits IS NOT NULL AND jsonb_typeof(p_payment_splits) <> 'array' THEN
        RAISE EXCEPTION 'Payment splits must be a JSON array';
    END IF;

    IF p_payment_splits IS NULL OR jsonb_array_length(p_payment_splits) = 0 THEN
        IF p_payment_mode_id IS NULL THEN
            SELECT mode_id INTO v_credit_mode_id
              FROM tbl_payment_mode
             WHERE company_id=p_company_id AND mode_type='CREDIT' AND is_active
             ORDER BY display_order,mode_id LIMIT 1;
            IF v_credit_mode_id IS NULL THEN
                RAISE EXCEPTION 'Active Credit / Udhar payment mode is missing';
            END IF;
            p_payment_mode_id := v_credit_mode_id;
        END IF;
        p_payment_splits := jsonb_build_array(jsonb_build_object(
            'payment_mode_id',p_payment_mode_id,
            'bank_account_id',p_bank_account_id,
            'amount',v_grand,
            'reference_no',p_reference_no));
    END IF;

    FOR v_split IN
        SELECT x.value AS j
          FROM jsonb_array_elements(p_payment_splits) AS x(value)
    LOOP
        v_split_amount := (v_split.j->>'amount')::NUMERIC;
        IF v_split_amount IS NULL OR v_split_amount <= 0 OR
           v_split_amount <> fn_get_round2(v_split_amount) THEN
            RAISE EXCEPTION 'Payment split amounts must be positive and limited to two decimal places';
        END IF;
        v_settlement_ledger := NULL;
        SELECT mode_type, linked_ledger_id
          INTO v_split_mode_type, v_settlement_ledger
          FROM tbl_payment_mode
         WHERE company_id=p_company_id
           AND mode_id=(v_split.j->>'payment_mode_id')::INT
           AND is_active;
        IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;

        IF v_split_mode_type = 'CREDIT' THEN
            IF NULLIF(v_split.j->>'bank_account_id','') IS NOT NULL THEN
                RAISE EXCEPTION 'Credit / Udhar does not use a bank account';
            END IF;
            v_credit_total := v_credit_total + v_split_amount;
        ELSE
            IF v_split_mode_type IN ('BANK','UPI','CHEQUE') THEN
                IF NULLIF(v_split.j->>'bank_account_id','') IS NULL THEN
                    RAISE EXCEPTION 'A bank account is required for this payment mode';
                END IF;
                SELECT linked_ledger_id INTO v_settlement_ledger
                  FROM acc_company_bank
                 WHERE company_id=p_company_id
                   AND account_id=(v_split.j->>'bank_account_id')::INT
                   AND bcode=v_bcode
                   AND is_active;
            ELSIF v_split_mode_type <> 'CASH' OR
                  NULLIF(v_split.j->>'bank_account_id','') IS NOT NULL THEN
                RAISE EXCEPTION 'Choose a supported payment mode and matching bank account';
            END IF;
            IF v_settlement_ledger IS NULL THEN
                RAISE EXCEPTION 'A valid payment ledger is required';
            END IF;
            v_paid_total := v_paid_total + v_split_amount;
            PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,
                v_settlement_ledger,CASE WHEN v_is_sale <> v_is_return THEN 'Dr' ELSE 'Cr' END,
                v_split_amount,NULL,p_cost_center_id,NULL,'VOUCHER_LINE',
                NULLIF(v_split.j->>'reference_no',''));
        END IF;

        INSERT INTO tbl_voucher_payment_split(
            company_id,voucher_id,payment_mode_id,bank_account_id,amount,
            reference_no,payment_date)
        VALUES(p_company_id,p_voucher_id,(v_split.j->>'payment_mode_id')::INT,
            NULLIF(v_split.j->>'bank_account_id','')::INT,v_split_amount,
            NULLIF(v_split.j->>'reference_no',''),p_voucher_date);
    END LOOP;

    IF v_paid_total + v_credit_total > v_grand THEN
        RAISE EXCEPTION 'Payment splits exceed the bill total';
    END IF;
    IF v_paid_total + v_credit_total < v_grand THEN
        SELECT mode_id INTO v_credit_mode_id
          FROM tbl_payment_mode
         WHERE company_id=p_company_id AND mode_type='CREDIT' AND is_active
         ORDER BY display_order,mode_id LIMIT 1;
        IF v_credit_mode_id IS NULL THEN
            RAISE EXCEPTION 'Active Credit / Udhar payment mode is missing';
        END IF;
        v_split_amount := v_grand - v_paid_total - v_credit_total;
        v_credit_total := v_credit_total + v_split_amount;
        INSERT INTO tbl_voucher_payment_split(
            company_id,voucher_id,payment_mode_id,amount,payment_date)
        VALUES(p_company_id,p_voucher_id,v_credit_mode_id,v_split_amount,p_voucher_date);
    END IF;

    IF v_paid_total + v_credit_total <> v_grand THEN
        RAISE EXCEPTION 'Payment splits must equal the bill total';
    END IF;

    -- The open balance is posted to the party ledger; paid amounts use their
    -- cash/bank ledgers above.
    IF v_credit_total > 0 THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date, v_party_ledger,
            CASE WHEN v_is_sale <> v_is_return THEN 'Dr' ELSE 'Cr' END, v_credit_total, NULL,
            p_cost_center_id, NULL, 'VOUCHER_LINE', p_narration);
    END IF;
    END IF;

    -- Round-off side
    IF v_roff <> 0 THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            fn_get_system_ledger(p_company_id, 'SYS_ROUND_OFF'),
            CASE WHEN (v_roff > 0) = (v_is_sale <> v_is_return) THEN 'Cr' ELSE 'Dr' END,
            ABS(v_roff), NULL, NULL, NULL, 'VOUCHER_LINE', 'Round off');
    END IF;

    -- Dispatch and e-Way Bill details
    IF p_dispatch IS NOT NULL THEN
        INSERT INTO tbl_bill_dispatch_eway (company_id, voucher_id,
            buyers_order_no, buyers_order_date, delivery_note_no, delivery_note_date,
            dispatch_doc_no, dispatched_through, lr_rr_no, lr_rr_date, destination,
            motor_vehicle_no, dispatch_remarks, bill_details_text,
            eway_bill_no, eway_doc_no, eway_mode_code, eway_generated_at, eway_generated_by_gstin,
            approx_distance_km, eway_valid_upto, supply_type, transaction_type,
            dispatch_from_addr, ship_to_addr, ship_to_name, ship_to_gstin, ship_to_pan,
            ship_to_state, transporter_id, transporter_name,
            transporter_doc_no, transporter_doc_date, eway_vehicle_no, from_place, cewb_no)
        VALUES (p_company_id, p_voucher_id,
            p_dispatch->>'buyers_order_no', (p_dispatch->>'buyers_order_date')::DATE,
            p_dispatch->>'delivery_note_no', (p_dispatch->>'delivery_note_date')::DATE,
            p_dispatch->>'dispatch_doc_no', p_dispatch->>'dispatched_through',
            p_dispatch->>'lr_rr_no', (p_dispatch->>'lr_rr_date')::DATE,
            p_dispatch->>'destination', p_dispatch->>'motor_vehicle_no',
            p_dispatch->>'dispatch_remarks', p_dispatch->>'bill_details_text',
            p_dispatch->>'eway_bill_no', p_dispatch->>'eway_doc_no',
            (p_dispatch->>'eway_mode_code')::SMALLINT, (p_dispatch->>'eway_generated_at')::TIMESTAMP,
            p_dispatch->>'eway_generated_by_gstin', (p_dispatch->>'approx_distance_km')::INT,
            (p_dispatch->>'eway_valid_upto')::TIMESTAMP, p_dispatch->>'supply_type',
            COALESCE(p_dispatch->>'transaction_type', 'Regular'),
            p_dispatch->>'dispatch_from_addr', p_dispatch->>'ship_to_addr',
            p_dispatch->>'ship_to_name', p_dispatch->>'ship_to_gstin',
            p_dispatch->>'ship_to_pan', p_dispatch->>'ship_to_state',
            p_dispatch->>'transporter_id', p_dispatch->>'transporter_name',
            p_dispatch->>'transporter_doc_no', (p_dispatch->>'transporter_doc_date')::DATE,
            p_dispatch->>'eway_vehicle_no', p_dispatch->>'from_place', p_dispatch->>'cewb_no');
    END IF;

    PERFORM fn_post_finish(p_voucher_id, t_taxable, t_cgst, t_sgst, t_igst,
                                v_roff, v_grand, v_grand >= v_eway_bill_threshold);
    IF to_regclass('tbl_voucher_payment_split') IS NOT NULL THEN
        IF v_is_return THEN
            UPDATE tbl_voucher_master
               SET paid_amount=paid_amount+v_credit_total,
                   balance_due=balance_due-v_credit_total,
                   payment_status=CASE
                       WHEN balance_due-v_credit_total=0 THEN 'PAID'
                       ELSE 'PARTIAL'
                   END
             WHERE company_id=p_company_id
               AND voucher_id=p_original_voucher_id
               AND balance_due>=v_credit_total;
            IF NOT FOUND THEN
                RAISE EXCEPTION 'Return credit exceeds the original bill balance due';
            END IF;
            IF v_credit_total>0 THEN
                INSERT INTO tbl_voucher_settlement(
                    company_id,payment_voucher_id,bill_voucher_id,settled_amount,settlement_date)
                VALUES(p_company_id,p_voucher_id,p_original_voucher_id,v_credit_total,p_voucher_date);
            END IF;
            UPDATE tbl_voucher_master
               SET paid_amount=v_grand,balance_due=0,payment_status='PAID'
             WHERE company_id=p_company_id AND voucher_id=p_voucher_id;
        ELSE
            UPDATE tbl_voucher_master
               SET paid_amount=v_paid_total,
                   balance_due=v_credit_total,
                   payment_status=CASE
                       WHEN v_credit_total = 0 THEN 'PAID'
                       WHEN v_paid_total = 0 THEN 'UNPAID'
                       ELSE 'PARTIAL'
                   END
             WHERE company_id=p_company_id AND voucher_id=p_voucher_id;
        END IF;
    END IF;
END $$;

-- Receipts from customers and payments to vendors.
CREATE OR REPLACE PROCEDURE usp_settlement_core(
    INOUT p_voucher_id    BIGINT,
    IN    p_company_id    INT,
    IN    p_user_id       INT,
    IN    p_settle_type   TEXT,
    IN    p_voucher_date  DATE,
    IN    p_party_id      INT,
    IN    p_amount        NUMERIC,
    IN    p_bank_account_id INT DEFAULT NULL,
    IN    p_payment_mode_id INT DEFAULT NULL,
    IN    p_reference     TEXT DEFAULT NULL,
    IN    p_cost_center_id INT DEFAULT NULL,
    IN    p_narration     TEXT DEFAULT NULL,
    IN    p_payment_splits JSONB DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_fy INT; v_no TEXT; v_is_receipt BOOLEAN := (p_settle_type = 'RECEIPT');
    v_party_ledger INT; v_settle_ledger INT;
    v_split RECORD; v_mode_type TEXT; v_split_amount NUMERIC;
    v_split_total NUMERIC := 0;
BEGIN
    IF p_settle_type NOT IN ('RECEIPT','PAYMENT') THEN RAISE EXCEPTION 'Invalid settlement type'; END IF;
    IF p_amount IS NULL OR p_amount <= 0 THEN RAISE EXCEPTION 'Amount must be positive'; END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_fy := fn_get_fy_id(p_company_id, p_voucher_date);

    IF v_is_receipt THEN
        SELECT linked_ledger_id INTO v_party_ledger FROM tbl_customer_master
         WHERE customer_id = p_party_id AND company_id = p_company_id AND is_active;
    ELSE
        SELECT linked_ledger_id INTO v_party_ledger FROM tbl_vendor_master
         WHERE vendor_id = p_party_id AND company_id = p_company_id AND is_active;
    END IF;
    IF v_party_ledger IS NULL THEN RAISE EXCEPTION 'Active party % not found', p_party_id; END IF;

    IF p_payment_splits IS NOT NULL AND jsonb_typeof(p_payment_splits)<>'array' THEN
        RAISE EXCEPTION 'Payment splits must be a JSON array';
    END IF;
    IF p_payment_splits IS NULL OR jsonb_array_length(p_payment_splits)=0 THEN
        IF p_payment_mode_id IS NULL AND p_bank_account_id IS NOT NULL THEN
            SELECT mode_id INTO p_payment_mode_id
              FROM tbl_payment_mode
             WHERE company_id=p_company_id AND mode_type='BANK' AND is_active
             ORDER BY display_order,mode_id LIMIT 1;
        END IF;
        IF p_payment_mode_id IS NULL THEN
            RAISE EXCEPTION 'A valid payment mode or bank account is required';
        END IF;
        p_payment_splits := jsonb_build_array(jsonb_build_object(
            'payment_mode_id',p_payment_mode_id,
            'bank_account_id',p_bank_account_id,
            'amount',p_amount,
            'reference_no',p_reference));
    END IF;

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, p_settle_type);
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, customer_id, vendor_id, payment_mode_id, bank_account_id,
        reference_no, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, p_settle_type, p_voucher_date, 'DRAFT',
        CASE WHEN v_is_receipt THEN 'CUSTOMER' ELSE 'VENDOR' END,
        CASE WHEN v_is_receipt THEN p_party_id END,
        CASE WHEN NOT v_is_receipt THEN p_party_id END,
        p_payment_mode_id, p_bank_account_id, p_reference, p_narration, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    FOR v_split IN
        SELECT x.value AS j
          FROM jsonb_array_elements(p_payment_splits) x(value)
    LOOP
        v_split_amount := (v_split.j->>'amount')::NUMERIC;
        IF v_split_amount IS NULL OR v_split_amount<=0 OR
           v_split_amount<>fn_get_round2(v_split_amount) THEN
            RAISE EXCEPTION 'Payment split amounts must be positive and limited to two decimal places';
        END IF;
        v_settle_ledger := NULL;
        SELECT mode_type,linked_ledger_id INTO v_mode_type,v_settle_ledger
          FROM tbl_payment_mode
         WHERE company_id=p_company_id
           AND mode_id=(v_split.j->>'payment_mode_id')::INT
           AND is_active;
        IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;
        IF v_mode_type='CREDIT' THEN
            RAISE EXCEPTION 'Money Received and Money Paid cannot use Credit / Udhar';
        ELSIF v_mode_type IN ('BANK','UPI','CHEQUE') THEN
            IF NULLIF(v_split.j->>'bank_account_id','') IS NULL THEN
                RAISE EXCEPTION 'A bank account is required for this payment mode';
            END IF;
            SELECT linked_ledger_id INTO v_settle_ledger
              FROM acc_company_bank
             WHERE company_id=p_company_id
               AND account_id=(v_split.j->>'bank_account_id')::INT
               AND (p_bcode IS NULL OR bcode=p_bcode)
               AND is_active;
        ELSIF v_mode_type<>'CASH' OR NULLIF(v_split.j->>'bank_account_id','') IS NOT NULL THEN
            RAISE EXCEPTION 'Choose a supported payment mode and matching bank account';
        END IF;
        IF v_settle_ledger IS NULL THEN RAISE EXCEPTION 'A valid payment ledger is required'; END IF;

        -- Receipt: Dr settlement; Payment: Cr settlement.
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_settle_ledger,
            CASE WHEN v_is_receipt THEN 'Dr' ELSE 'Cr' END,v_split_amount,NULL,
            p_cost_center_id,NULL,'VOUCHER_LINE',
            COALESCE(NULLIF(v_split.j->>'reference_no',''),p_narration));
        INSERT INTO tbl_voucher_payment_split(
            company_id,voucher_id,payment_mode_id,bank_account_id,amount,reference_no,payment_date)
        VALUES(p_company_id,p_voucher_id,(v_split.j->>'payment_mode_id')::INT,
            NULLIF(v_split.j->>'bank_account_id','')::INT,v_split_amount,
            NULLIF(v_split.j->>'reference_no',''),p_voucher_date);
        v_split_total := v_split_total+v_split_amount;
    END LOOP;
    IF v_split_total<>p_amount THEN
        RAISE EXCEPTION 'Payment splits must equal the voucher amount';
    END IF;

    -- Receipt: Cr party; Payment: Dr party.
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date, v_party_ledger,
        CASE WHEN v_is_receipt THEN 'Cr' ELSE 'Dr' END, p_amount, NULL,
        p_cost_center_id, NULL, 'VOUCHER_LINE', p_narration);

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, p_amount, FALSE);
END $$;

DROP PROCEDURE IF EXISTS usp_sale_post(
    BIGINT,INT,INT,DATE,INT,JSONB,TEXT,INT,INT,INT,INT,NUMERIC,INT,TEXT,DATE,JSONB,TEXT,JSONB);
CREATE OR REPLACE PROCEDURE usp_sale_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_items JSONB,
    IN p_sub_type TEXT DEFAULT 'BILL_OF_SUPPLY',
    IN p_consignee_id INT DEFAULT NULL,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_vehicle_id INT DEFAULT NULL,
    IN p_manual_round_off NUMERIC DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_reference_no TEXT DEFAULT NULL,
    IN p_reference_date DATE DEFAULT NULL,
    IN p_dispatch JSONB DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_original_voucher_id BIGINT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_bill_core(
        p_voucher_id, p_company_id, p_user_id, 'SALE', p_voucher_date,
        p_party_id, p_items, p_sub_type, p_consignee_id,
        p_payment_mode_id, p_bank_account_id, p_vehicle_id,
        p_manual_round_off, p_cost_center_id, p_reference_no,
        p_reference_date, p_dispatch, p_narration, p_payment_splits,p_original_voucher_id,p_bcode);
END $$;

DROP PROCEDURE IF EXISTS usp_purchase_post(
    BIGINT,INT,INT,DATE,INT,JSONB,TEXT,INT,INT,INT,INT,NUMERIC,INT,TEXT,DATE,JSONB,TEXT,JSONB);
CREATE OR REPLACE PROCEDURE usp_purchase_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_items JSONB,
    IN p_sub_type TEXT DEFAULT 'BILL_OF_SUPPLY',
    IN p_consignee_id INT DEFAULT NULL,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_vehicle_id INT DEFAULT NULL,
    IN p_manual_round_off NUMERIC DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_reference_no TEXT DEFAULT NULL,
    IN p_reference_date DATE DEFAULT NULL,
    IN p_dispatch JSONB DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_original_voucher_id BIGINT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_bill_core(
        p_voucher_id, p_company_id, p_user_id, 'PURCHASE', p_voucher_date,
        p_party_id, p_items, p_sub_type, p_consignee_id,
        p_payment_mode_id, p_bank_account_id, p_vehicle_id,
        p_manual_round_off, p_cost_center_id, p_reference_no,
        p_reference_date, p_dispatch, p_narration, p_payment_splits,p_original_voucher_id,p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_sale_return_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_items JSONB,
    IN p_original_voucher_id BIGINT,
    IN p_sub_type TEXT DEFAULT 'CREDIT_NOTE',
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_vehicle_id INT DEFAULT NULL,
    IN p_manual_round_off NUMERIC DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_reference_no TEXT DEFAULT NULL,
    IN p_reference_date DATE DEFAULT NULL,
    IN p_dispatch JSONB DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_bill_core(
        p_voucher_id,p_company_id,p_user_id,'SALE_RETURN',p_voucher_date,
        p_party_id,p_items,p_sub_type,NULL,p_payment_mode_id,p_bank_account_id,
        p_vehicle_id,p_manual_round_off,p_cost_center_id,p_reference_no,
        p_reference_date,p_dispatch,p_narration,p_payment_splits,p_original_voucher_id,p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_purchase_return_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_items JSONB,
    IN p_original_voucher_id BIGINT,
    IN p_sub_type TEXT DEFAULT 'DEBIT_NOTE',
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_vehicle_id INT DEFAULT NULL,
    IN p_manual_round_off NUMERIC DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_reference_no TEXT DEFAULT NULL,
    IN p_reference_date DATE DEFAULT NULL,
    IN p_dispatch JSONB DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_bill_core(
        p_voucher_id,p_company_id,p_user_id,'PURCHASE_RETURN',p_voucher_date,
        p_party_id,p_items,p_sub_type,NULL,p_payment_mode_id,p_bank_account_id,
        p_vehicle_id,p_manual_round_off,p_cost_center_id,p_reference_no,
        p_reference_date,p_dispatch,p_narration,p_payment_splits,p_original_voucher_id,p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_receipt_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_amount NUMERIC,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_reference TEXT DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_settlement_core(
        p_voucher_id, p_company_id, p_user_id, 'RECEIPT',
        p_voucher_date, p_party_id, p_amount, p_bank_account_id,
        p_payment_mode_id, p_reference, p_cost_center_id, p_narration,p_payment_splits,p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_payment_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_amount NUMERIC,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_reference TEXT DEFAULT NULL,
    IN p_cost_center_id INT DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_payment_splits JSONB DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    CALL usp_settlement_core(
        p_voucher_id, p_company_id, p_user_id, 'PAYMENT',
        p_voucher_date, p_party_id, p_amount, p_bank_account_id,
        p_payment_mode_id, p_reference, p_cost_center_id, p_narration,p_payment_splits,p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_quick_voucher_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_voucher_type TEXT,
    IN p_voucher_date DATE,
    IN p_ledger_id INT,
    IN p_amount NUMERIC,
    IN p_payment_mode_id INT,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_reference TEXT DEFAULT NULL,
    IN p_narration TEXT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_is_expense BOOLEAN := p_voucher_type='PAYMENT';
    v_expected_nature TEXT;
    v_ledger_nature TEXT;
    v_mode_type TEXT;
    v_settlement_ledger INT;
    v_fy INT;
    v_voucher_no TEXT;
BEGIN
    IF p_voucher_type NOT IN ('PAYMENT','RECEIPT') THEN
        RAISE EXCEPTION 'Quick voucher must be PAYMENT or RECEIPT';
    END IF;
    IF p_amount IS NULL OR p_amount<=0 OR p_amount<>fn_get_round2(p_amount) THEN
        RAISE EXCEPTION 'Amount must be positive and limited to two decimal places';
    END IF;
    PERFORM set_config('app.user_id',p_user_id::TEXT,TRUE);
    PERFORM set_config('app.branch_bcode',COALESCE(p_bcode,''),TRUE);
    v_expected_nature := CASE WHEN v_is_expense THEN 'EXPENSE' ELSE 'INCOME' END;
    SELECT g.nature INTO v_ledger_nature
      FROM acc_ledger l
      JOIN acc_account_group g ON g.group_id=l.group_id
     WHERE l.company_id=p_company_id AND l.ledger_id=p_ledger_id
        AND l.is_active;
    IF v_ledger_nature IS DISTINCT FROM v_expected_nature THEN
        RAISE EXCEPTION 'Choose an active % ledger',lower(v_expected_nature);
    END IF;

    SELECT mode_type,linked_ledger_id INTO v_mode_type,v_settlement_ledger
      FROM tbl_payment_mode
     WHERE company_id=p_company_id AND mode_id=p_payment_mode_id AND is_active;
    IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;
    IF v_mode_type='CREDIT' THEN
        RAISE EXCEPTION 'Quick expense and income entries cannot use Credit / Udhar';
    ELSIF v_mode_type IN ('BANK','UPI','CHEQUE') THEN
        IF p_bank_account_id IS NULL THEN
            RAISE EXCEPTION 'A bank account is required for this payment mode';
        END IF;
        SELECT linked_ledger_id INTO v_settlement_ledger
          FROM acc_company_bank
         WHERE company_id=p_company_id AND account_id=p_bank_account_id
           AND (p_bcode IS NULL OR bcode=p_bcode) AND is_active;
    ELSIF v_mode_type<>'CASH' OR p_bank_account_id IS NOT NULL THEN
        RAISE EXCEPTION 'Choose a supported payment mode and matching bank account';
    END IF;
    IF v_settlement_ledger IS NULL THEN RAISE EXCEPTION 'Payment ledger not found'; END IF;

    v_fy := fn_get_fy_id(p_company_id,p_voucher_date);
    v_voucher_no := fn_get_next_voucher_no(p_company_id,v_fy,p_voucher_type);
    INSERT INTO tbl_voucher_master(
        company_id,fy_id,voucher_no,voucher_type,voucher_date,voucher_status,
        payment_mode_id,bank_account_id,reference_no,narration,created_by)
    VALUES(p_company_id,v_fy,v_voucher_no,p_voucher_type,p_voucher_date,'DRAFT',
        p_payment_mode_id,p_bank_account_id,NULLIF(btrim(p_reference), ''),
        NULLIF(btrim(p_narration), ''),p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    IF v_is_expense THEN
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,p_ledger_id,
            'Dr',p_amount,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_settlement_ledger,
            'Cr',p_amount,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    ELSE
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_settlement_ledger,
            'Dr',p_amount,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,p_ledger_id,
            'Cr',p_amount,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    END IF;
    INSERT INTO tbl_voucher_payment_split(
        company_id,voucher_id,payment_mode_id,bank_account_id,amount,reference_no,payment_date)
    VALUES(p_company_id,p_voucher_id,p_payment_mode_id,p_bank_account_id,p_amount,
        NULLIF(btrim(p_reference), ''),p_voucher_date);
    PERFORM fn_post_finish(p_voucher_id,0,0,0,0,0,p_amount,FALSE);
END $$;

CREATE OR REPLACE PROCEDURE usp_udhar_settlement_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_settlement_type TEXT,
    IN p_voucher_date DATE,
    IN p_party_id INT,
    IN p_allocations JSONB,
    IN p_payment_splits JSONB,
    IN p_narration TEXT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_is_receipt BOOLEAN := p_settlement_type='RECEIPT';
    v_party_type TEXT;
    v_bill_type TEXT;
    v_party_ledger INT;
    v_fy INT;
    v_voucher_no TEXT;
    v_total NUMERIC := 0;
    v_split_total NUMERIC := 0;
    v_allocation RECORD;
    v_split RECORD;
    v_balance NUMERIC;
    v_amount NUMERIC;
    v_mode_type TEXT;
    v_settlement_ledger INT;
    v_bcode TEXT;
BEGIN
    IF p_settlement_type NOT IN ('RECEIPT','PAYMENT') THEN
        RAISE EXCEPTION 'Udhar settlement must be RECEIPT or PAYMENT';
    END IF;
    IF p_allocations IS NULL OR jsonb_typeof(p_allocations)<>'array'
       OR jsonb_array_length(p_allocations)=0 THEN
        RAISE EXCEPTION 'Allocate the payment to at least one pending bill';
    END IF;
    IF p_payment_splits IS NULL OR jsonb_typeof(p_payment_splits)<>'array'
       OR jsonb_array_length(p_payment_splits)=0 THEN
        RAISE EXCEPTION 'Add at least one payment mode';
    END IF;
    IF EXISTS (
        SELECT 1
          FROM jsonb_array_elements(p_allocations) x(value)
         GROUP BY (x.value->>'bill_voucher_id')::BIGINT
        HAVING count(*)>1
    ) THEN
        RAISE EXCEPTION 'A bill can only appear once in the allocation list';
    END IF;

    PERFORM set_config('app.user_id',p_user_id::TEXT,TRUE);
    PERFORM set_config('app.branch_bcode',COALESCE(p_bcode,''),TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    v_fy := fn_get_fy_id(p_company_id,p_voucher_date);
    v_party_type := CASE WHEN v_is_receipt THEN 'CUSTOMER' ELSE 'VENDOR' END;
    v_bill_type := CASE WHEN v_is_receipt THEN 'SALE' ELSE 'PURCHASE' END;

    IF v_is_receipt THEN
        SELECT linked_ledger_id INTO v_party_ledger
          FROM tbl_customer_master
         WHERE company_id=p_company_id AND customer_id=p_party_id AND is_active;
    ELSE
        SELECT linked_ledger_id INTO v_party_ledger
          FROM tbl_vendor_master
         WHERE company_id=p_company_id AND vendor_id=p_party_id AND is_active;
    END IF;
    IF v_party_ledger IS NULL THEN RAISE EXCEPTION 'Active party not found'; END IF;

    v_voucher_no := fn_get_next_voucher_no(p_company_id,v_fy,p_settlement_type);
    INSERT INTO tbl_voucher_master(
        company_id,fy_id,voucher_no,voucher_type,voucher_date,voucher_status,
        party_type,customer_id,vendor_id,narration,created_by)
    VALUES(p_company_id,v_fy,v_voucher_no,p_settlement_type,p_voucher_date,'DRAFT',
        v_party_type,CASE WHEN v_is_receipt THEN p_party_id END,
        CASE WHEN NOT v_is_receipt THEN p_party_id END,p_narration,p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    FOR v_allocation IN
        SELECT x.value AS j
          FROM jsonb_array_elements(p_allocations) x(value)
    LOOP
        v_amount := (v_allocation.j->>'amount')::NUMERIC;
        IF v_amount IS NULL OR v_amount<=0 OR v_amount<>fn_get_round2(v_amount) THEN
            RAISE EXCEPTION 'Bill allocations must be positive and limited to two decimal places';
        END IF;

        SELECT balance_due INTO v_balance
          FROM tbl_voucher_master
         WHERE company_id=p_company_id
           AND voucher_id=(v_allocation.j->>'bill_voucher_id')::BIGINT
           AND bcode=v_bcode
           AND voucher_type=v_bill_type
           AND voucher_status='POSTED'
           AND balance_due>0
           AND CASE WHEN v_is_receipt THEN customer_id=p_party_id ELSE vendor_id=p_party_id END
         FOR UPDATE;
        IF NOT FOUND THEN RAISE EXCEPTION 'Pending bill not found for this party'; END IF;
        IF v_amount>v_balance THEN
            RAISE EXCEPTION 'Allocation exceeds the bill balance due';
        END IF;

        UPDATE tbl_voucher_master
           SET paid_amount=paid_amount+v_amount,
               balance_due=balance_due-v_amount,
               payment_status=CASE
                   WHEN balance_due-v_amount=0 THEN 'PAID'
                   WHEN paid_amount+v_amount=0 THEN 'UNPAID'
                   ELSE 'PARTIAL'
               END
         WHERE company_id=p_company_id
           AND voucher_id=(v_allocation.j->>'bill_voucher_id')::BIGINT;

        INSERT INTO tbl_voucher_settlement(
            company_id,payment_voucher_id,bill_voucher_id,settled_amount,settlement_date)
        VALUES(p_company_id,p_voucher_id,
            (v_allocation.j->>'bill_voucher_id')::BIGINT,v_amount,p_voucher_date);
        v_total := v_total+v_amount;
    END LOOP;

    FOR v_split IN
        SELECT x.value AS j
          FROM jsonb_array_elements(p_payment_splits) x(value)
    LOOP
        v_amount := (v_split.j->>'amount')::NUMERIC;
        IF v_amount IS NULL OR v_amount<=0 OR v_amount<>fn_get_round2(v_amount) THEN
            RAISE EXCEPTION 'Payment splits must be positive and limited to two decimal places';
        END IF;
        v_settlement_ledger := NULL;
        SELECT mode_type,linked_ledger_id INTO v_mode_type,v_settlement_ledger
          FROM tbl_payment_mode
         WHERE company_id=p_company_id
           AND mode_id=(v_split.j->>'payment_mode_id')::INT
           AND is_active;
        IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;
        IF v_mode_type='CREDIT' THEN
            RAISE EXCEPTION 'Udhar collection/payment cannot use Credit / Udhar as a payment mode';
        ELSIF v_mode_type IN ('BANK','UPI','CHEQUE') THEN
            IF NULLIF(v_split.j->>'bank_account_id','') IS NULL THEN
                RAISE EXCEPTION 'A bank account is required for this payment mode';
            END IF;
            SELECT linked_ledger_id INTO v_settlement_ledger
              FROM acc_company_bank
             WHERE company_id=p_company_id
                AND account_id=(v_split.j->>'bank_account_id')::INT
                AND bcode=v_bcode AND is_active;
        ELSIF v_mode_type<>'CASH' OR NULLIF(v_split.j->>'bank_account_id','') IS NOT NULL THEN
            RAISE EXCEPTION 'Choose a supported payment mode and matching bank account';
        END IF;
        IF v_settlement_ledger IS NULL THEN RAISE EXCEPTION 'Payment ledger not found'; END IF;

        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,
            v_settlement_ledger,CASE WHEN v_is_receipt THEN 'Dr' ELSE 'Cr' END,
            v_amount,NULL,NULL,NULL,'VOUCHER_LINE',NULLIF(v_split.j->>'reference_no',''));
        INSERT INTO tbl_voucher_payment_split(
            company_id,voucher_id,payment_mode_id,bank_account_id,amount,reference_no,payment_date)
        VALUES(p_company_id,p_voucher_id,(v_split.j->>'payment_mode_id')::INT,
            NULLIF(v_split.j->>'bank_account_id','')::INT,v_amount,
            NULLIF(v_split.j->>'reference_no',''),p_voucher_date);
        v_split_total := v_split_total+v_amount;
    END LOOP;
    IF v_split_total<>v_total THEN
        RAISE EXCEPTION 'Payment split total must equal total bill allocations';
    END IF;

    IF v_is_receipt THEN
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_party_ledger,
            'Cr',v_total,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    ELSE
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_voucher_date,v_party_ledger,
            'Dr',v_total,NULL,NULL,NULL,'VOUCHER_LINE',p_narration);
    END IF;
    PERFORM fn_post_finish(p_voucher_id,0,0,0,0,0,v_total,FALSE);
END $$;

-- Manual journal. p_lines: [{ledger_id, dr_cr, amount, category_tag,
--                             cost_center_id, vehicle_id, narration}]
CREATE OR REPLACE PROCEDURE usp_journal_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_voucher_date DATE,
    IN    p_lines      JSONB,
    IN    p_narration  TEXT DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_fy INT; v_no TEXT; el RECORD; v_dr NUMERIC; v_cr NUMERIC;
BEGIN
    IF p_lines IS NULL OR jsonb_array_length(p_lines) < 2 THEN
        RAISE EXCEPTION 'A journal needs at least two lines';
    END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_fy := fn_get_fy_id(p_company_id, p_voucher_date);

    SELECT COALESCE(SUM(CASE WHEN x.e->>'dr_cr' = 'Dr' THEN (x.e->>'amount')::NUMERIC END), 0),
           COALESCE(SUM(CASE WHEN x.e->>'dr_cr' = 'Cr' THEN (x.e->>'amount')::NUMERIC END), 0)
      INTO v_dr, v_cr
      FROM jsonb_array_elements(p_lines) AS x(e);
    IF v_dr <> v_cr OR v_dr = 0 THEN
        RAISE EXCEPTION 'Journal not balanced: Dr % vs Cr %', v_dr, v_cr;
    END IF;

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'JOURNAL');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'JOURNAL', p_voucher_date, 'DRAFT', 'NONE', p_narration, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    FOR el IN SELECT x.e AS j FROM jsonb_array_elements(p_lines) AS x(e) LOOP
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date,
            (el.j->>'ledger_id')::INT, el.j->>'dr_cr', (el.j->>'amount')::NUMERIC,
            el.j->>'category_tag', (el.j->>'cost_center_id')::INT, (el.j->>'vehicle_id')::INT,
            'VOUCHER_LINE', COALESCE(el.j->>'narration', p_narration));
    END LOOP;

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, v_dr, FALSE);
END $$;

CREATE OR REPLACE PROCEDURE usp_contra_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_voucher_date DATE,
    IN    p_from_ledger_id INT,
    IN    p_to_ledger_id   INT,
    IN    p_amount     NUMERIC,
    IN    p_narration  TEXT DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_fy INT; v_no TEXT;
BEGIN
    IF p_amount IS NULL OR p_amount <= 0 THEN RAISE EXCEPTION 'Amount must be positive'; END IF;
    IF p_from_ledger_id = p_to_ledger_id THEN RAISE EXCEPTION 'Source and destination must differ'; END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_fy := fn_get_fy_id(p_company_id, p_voucher_date);

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'CONTRA');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'CONTRA', p_voucher_date, 'DRAFT', 'NONE', p_narration, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date, p_to_ledger_id,
        'Dr', p_amount, NULL, NULL, NULL, 'VOUCHER_LINE', p_narration);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_voucher_date, p_from_ledger_id,
        'Cr', p_amount, NULL, NULL, NULL, 'VOUCHER_LINE', p_narration);

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, p_amount, FALSE);
END $$;

-- Loan disbursement: Dr bank, Cr loan principal. One disbursement per loan.
CREATE OR REPLACE PROCEDURE usp_loan_upd(
    INOUT p_loan_id INT,
    IN    p_company_id INT,
    IN    p_user_id INT,
    IN    p_loan_name TEXT,
    IN    p_loan_type TEXT,
    IN    p_principal_amount NUMERIC,
    IN    p_interest_rate NUMERIC,
    IN    p_emi_amount NUMERIC,
    IN    p_total_installments INT,
    IN    p_start_date DATE,
    IN    p_principal_ledger_id INT,
    IN    p_interest_ledger_id INT,
    IN    p_vehicle_id INT DEFAULT NULL,
    IN    p_lender_bank_name TEXT DEFAULT NULL,
    IN    p_loan_account_no TEXT DEFAULT NULL,
    IN    p_next_emi_date DATE DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_loan_name IS NULL OR btrim(p_loan_name) = '' THEN
        RAISE EXCEPTION 'Loan name is required';
    END IF;
    IF p_loan_type NOT IN ('CAR_LOAN','BUSINESS_LOAN') THEN
        RAISE EXCEPTION 'Invalid loan type %', p_loan_type;
    END IF;
    IF p_principal_amount IS NULL OR p_principal_amount <= 0 OR
       p_interest_rate IS NULL OR p_interest_rate < 0 OR
       p_emi_amount IS NULL OR p_emi_amount <= 0 OR
       p_total_installments IS NULL OR p_total_installments <= 0 THEN
        RAISE EXCEPTION 'Loan principal, rate, EMI and installment count are invalid';
    END IF;
    IF p_next_emi_date IS NOT NULL AND p_next_emi_date < p_start_date THEN
        RAISE EXCEPTION 'Next EMI date cannot be before the loan start date';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id=l.group_id
         WHERE l.ledger_id=p_principal_ledger_id AND l.company_id=p_company_id
           AND l.is_active AND g.nature='LIABILITY'
           AND g.group_name IN ('Secured Loans','Unsecured Loans')
    ) THEN
        RAISE EXCEPTION 'Choose an active secured/unsecured loan liability ledger';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id=l.group_id
         WHERE l.ledger_id=p_interest_ledger_id AND l.company_id=p_company_id
           AND l.is_active AND g.nature='EXPENSE'
    ) THEN
        RAISE EXCEPTION 'Choose an active expense ledger for interest';
    END IF;
    IF p_vehicle_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_vehicle_master
         WHERE vehicle_id=p_vehicle_id AND company_id=p_company_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Active vehicle % not found', p_vehicle_id;
    END IF;

    IF p_loan_id IS NULL THEN
        INSERT INTO tbl_loanmaster (
            company_id,vehicle_id,loan_name,lender_bank_name,loan_account_no,loan_type,
            principal_amount,interest_rate,emi_amount,total_installments,
            outstanding_principal,start_date,next_emi_date,principal_ledger_id,interest_ledger_id
        )
        VALUES (
            p_company_id,p_vehicle_id,btrim(p_loan_name),NULLIF(btrim(p_lender_bank_name),''),
            NULLIF(btrim(p_loan_account_no),''),p_loan_type,p_principal_amount,p_interest_rate,
            p_emi_amount,p_total_installments,p_principal_amount,p_start_date,
            COALESCE(p_next_emi_date,(p_start_date + INTERVAL '1 month')::DATE),
            p_principal_ledger_id,p_interest_ledger_id
        )
        RETURNING loan_id INTO p_loan_id;
    ELSE
        IF EXISTS (
            SELECT 1 FROM tbl_voucher_master
             WHERE loan_id=p_loan_id AND voucher_status='POSTED'
        ) THEN
            RAISE EXCEPTION 'A loan cannot be edited after a voucher has been posted';
        END IF;
        UPDATE tbl_loanmaster
           SET vehicle_id=p_vehicle_id,
               loan_name=btrim(p_loan_name),
               lender_bank_name=NULLIF(btrim(p_lender_bank_name),''),
               loan_account_no=NULLIF(btrim(p_loan_account_no),''),
               loan_type=p_loan_type,
               principal_amount=p_principal_amount,
               interest_rate=p_interest_rate,
               emi_amount=p_emi_amount,
               total_installments=p_total_installments,
               outstanding_principal=p_principal_amount,
               start_date=p_start_date,
               next_emi_date=COALESCE(p_next_emi_date,(p_start_date + INTERVAL '1 month')::DATE),
               principal_ledger_id=p_principal_ledger_id,
               interest_ledger_id=p_interest_ledger_id
         WHERE loan_id=p_loan_id AND company_id=p_company_id
        RETURNING loan_id INTO p_loan_id;
        IF p_loan_id IS NULL THEN
            RAISE EXCEPTION 'Loan not found for company %', p_company_id;
        END IF;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_loan_disburse_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_loan_id    INT,
    IN    p_disburse_date DATE,
    IN    p_bank_ledger_id INT,
    IN    p_narration  TEXT DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_loan RECORD; v_fy INT; v_no TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    SELECT * INTO v_loan FROM tbl_loanmaster
     WHERE loan_id = p_loan_id AND company_id = p_company_id FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Loan % not found', p_loan_id; END IF;
    IF v_loan.loan_status <> 'ACTIVE' THEN RAISE EXCEPTION 'Loan is not active'; END IF;
    IF EXISTS (SELECT 1 FROM tbl_voucher_master
                WHERE loan_id = p_loan_id AND voucher_type = 'JOURNAL' AND voucher_status = 'POSTED') THEN
        RAISE EXCEPTION 'Loan % already disbursed', p_loan_id;
    END IF;
    IF p_disburse_date < v_loan.start_date THEN
        RAISE EXCEPTION 'Disbursement date cannot precede the loan start date';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id=l.group_id
         WHERE l.ledger_id=p_bank_ledger_id AND l.company_id=p_company_id
           AND l.is_active AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
    ) THEN
        RAISE EXCEPTION 'An active cash/bank ledger is required for disbursement';
    END IF;
    v_fy := fn_get_fy_id(p_company_id, p_disburse_date);

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'JOURNAL');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, vehicle_id, loan_id, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'JOURNAL', p_disburse_date, 'DRAFT', 'NONE',
        v_loan.vehicle_id, p_loan_id, COALESCE(p_narration, 'Loan disbursement'), p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_disburse_date, p_bank_ledger_id,
        'Dr', v_loan.principal_amount, 'Loan Disbursement', NULL, NULL, 'VOUCHER_LINE', p_narration);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_disburse_date, v_loan.principal_ledger_id,
        'Cr', v_loan.principal_amount, 'Loan Disbursement', NULL, NULL, 'VOUCHER_LINE', p_narration);

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, v_loan.principal_amount, FALSE);
END $$;

-- Vehicle rental trip income.
CREATE OR REPLACE PROCEDURE usp_vehicle_upd(
    INOUT p_vehicle_id INT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_vehicle_no TEXT,
    IN    p_vehicle_model TEXT DEFAULT NULL,
    IN    p_owner_name TEXT DEFAULT NULL,
    IN    p_insurance_expiry DATE DEFAULT NULL,
    IN    p_permit_expiry DATE DEFAULT NULL,
    IN    p_fitness_expiry DATE DEFAULT NULL,
    IN    p_puc_expiry DATE DEFAULT NULL,
    IN    p_is_active BOOLEAN DEFAULT TRUE)
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    IF p_vehicle_no IS NULL OR btrim(p_vehicle_no) = '' THEN
        RAISE EXCEPTION 'Vehicle number is required';
    END IF;

    IF p_vehicle_id IS NULL THEN
        INSERT INTO tbl_vehicle_master (
            company_id, vehicle_no, vehicle_model, owner_name,
            insurance_expiry, permit_expiry, fitness_expiry, puc_expiry, is_active
        )
        VALUES (
            p_company_id, upper(btrim(p_vehicle_no)), NULLIF(btrim(p_vehicle_model), ''),
            NULLIF(btrim(p_owner_name), ''), p_insurance_expiry, p_permit_expiry,
            p_fitness_expiry, p_puc_expiry, p_is_active
        )
        RETURNING vehicle_id INTO p_vehicle_id;
    ELSE
        UPDATE tbl_vehicle_master
           SET vehicle_no = upper(btrim(p_vehicle_no)),
               vehicle_model = NULLIF(btrim(p_vehicle_model), ''),
               owner_name = NULLIF(btrim(p_owner_name), ''),
               insurance_expiry = p_insurance_expiry,
               permit_expiry = p_permit_expiry,
               fitness_expiry = p_fitness_expiry,
               puc_expiry = p_puc_expiry,
               is_active = p_is_active
         WHERE vehicle_id = p_vehicle_id AND company_id = p_company_id
        RETURNING vehicle_id INTO p_vehicle_id;
        IF p_vehicle_id IS NULL THEN
            RAISE EXCEPTION 'Vehicle not found for company %', p_company_id;
        END IF;
    END IF;
END $$;

DROP PROCEDURE IF EXISTS usp_trip_post(
    BIGINT,INT,INT,DATE,INT,NUMERIC,INT,INT,TEXT,TEXT,TEXT);
CREATE OR REPLACE PROCEDURE usp_trip_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_trip_date  DATE,
    IN    p_vehicle_id INT,
    IN    p_trip_amount NUMERIC,
    IN    p_customer_id INT DEFAULT NULL,
    IN    p_settlement_ledger_id INT DEFAULT NULL,
    IN    p_from_location TEXT DEFAULT NULL,
    IN    p_to_location   TEXT DEFAULT NULL,
    IN    p_remarks    TEXT DEFAULT NULL,
    IN    p_driver_name TEXT DEFAULT NULL,
    IN    p_driver_mobile TEXT DEFAULT NULL,
    IN    p_driver_pay_amount NUMERIC DEFAULT 0,
    IN    p_driver_pay_status TEXT DEFAULT 'PAID',
    IN    p_payment_splits JSONB DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_fy INT; v_no TEXT; v_dr_ledger INT; v_customer_ledger INT;
    v_cash_ledger INT; v_mode_type TEXT; v_mode_ledger INT; v_split RECORD;
    v_bank_id INT; v_split_amount NUMERIC;
    v_paid_total NUMERIC := 0; v_credit_total NUMERIC := 0;
    v_remaining NUMERIC;
BEGIN
    IF p_trip_amount IS NULL OR p_trip_amount <= 0 THEN RAISE EXCEPTION 'Trip amount must be positive'; END IF;
    IF COALESCE(p_driver_pay_amount, 0) < 0 OR
       p_driver_pay_status NOT IN ('PAID','UNPAID') THEN
        RAISE EXCEPTION 'Invalid driver payment amount or status';
    END IF;
    IF COALESCE(p_driver_pay_amount, 0) > 0 AND NULLIF(btrim(p_driver_name), '') IS NULL THEN
        RAISE EXCEPTION 'Driver name is required when driver pay is entered';
    END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_fy := fn_get_fy_id(p_company_id, p_trip_date);

    IF NOT EXISTS (SELECT 1 FROM tbl_vehicle_master
                    WHERE vehicle_id = p_vehicle_id AND company_id = p_company_id AND is_active) THEN
        RAISE EXCEPTION 'Active vehicle % not found', p_vehicle_id;
    END IF;

    IF p_customer_id IS NOT NULL THEN
        IF p_settlement_ledger_id IS NOT NULL AND p_payment_splits IS NULL THEN
            RAISE EXCEPTION 'Choose a customer or a settlement ledger, not both';
        END IF;
        SELECT linked_ledger_id INTO v_customer_ledger FROM tbl_customer_master
         WHERE customer_id = p_customer_id AND company_id = p_company_id AND is_active;
    ELSIF p_payment_splits IS NULL THEN
        v_dr_ledger := p_settlement_ledger_id;
        IF NOT EXISTS (
            SELECT 1 FROM acc_ledger l
            JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.ledger_id=p_settlement_ledger_id AND l.company_id=p_company_id
               AND l.is_active AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
        ) THEN
            RAISE EXCEPTION 'An active cash/bank ledger is required for a direct settlement';
        END IF;
    END IF;
    IF p_payment_splits IS NULL AND p_customer_id IS NOT NULL THEN
        v_dr_ledger := v_customer_ledger;
    END IF;
    IF p_payment_splits IS NULL AND v_dr_ledger IS NULL THEN
        RAISE EXCEPTION 'Customer or settlement ledger required';
    END IF;
    IF p_customer_id IS NOT NULL AND v_customer_ledger IS NULL THEN
        RAISE EXCEPTION 'Active customer ledger not found';
    END IF;

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'VEHICLE_TRIP');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, customer_id, vehicle_id, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'VEHICLE_TRIP', p_trip_date, 'DRAFT',
        CASE WHEN p_customer_id IS NULL THEN 'NONE' ELSE 'CUSTOMER' END,
        p_customer_id, p_vehicle_id, p_remarks, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    INSERT INTO tbl_vehicle_trip (company_id, vehicle_id, voucher_id, trip_date, from_location,
        to_location, customer_id, trip_amount, remarks, driver_name, driver_mobile,
        driver_pay_amount, driver_pay_status)
    VALUES (p_company_id, p_vehicle_id, p_voucher_id, p_trip_date, p_from_location,
        p_to_location, p_customer_id, p_trip_amount, p_remarks, NULLIF(btrim(p_driver_name), ''),
        NULLIF(btrim(p_driver_mobile), ''), COALESCE(p_driver_pay_amount, 0), p_driver_pay_status);

    IF p_payment_splits IS NULL THEN
        PERFORM fn_post_line(p_company_id, p_voucher_id, p_trip_date, v_dr_ledger,
            'Dr', p_trip_amount, NULL, NULL, NULL, 'TRIP', p_remarks);
        IF p_customer_id IS NULL THEN
            v_paid_total := p_trip_amount;
        ELSE
            v_credit_total := p_trip_amount;
        END IF;
    ELSE
        IF jsonb_typeof(p_payment_splits) <> 'array' THEN
            RAISE EXCEPTION 'Trip payment splits must be a non-empty JSON array';
        END IF;
        IF jsonb_array_length(p_payment_splits) = 0 THEN
            RAISE EXCEPTION 'Trip payment splits must be a non-empty JSON array';
        END IF;
        FOR v_split IN
            SELECT x.value AS j FROM jsonb_array_elements(p_payment_splits) AS x(value)
        LOOP
            v_split_amount := (v_split.j->>'amount')::NUMERIC;
            IF v_split_amount IS NULL OR v_split_amount <= 0 OR
               v_split_amount <> fn_get_round2(v_split_amount) THEN
                RAISE EXCEPTION 'Trip payment split amounts must be positive and limited to two decimal places';
            END IF;
            v_bank_id := NULLIF(v_split.j->>'bank_account_id','')::INT;
            SELECT mode_type, linked_ledger_id
              INTO v_mode_type, v_mode_ledger
              FROM tbl_payment_mode
             WHERE company_id=p_company_id
               AND mode_id=(v_split.j->>'payment_mode_id')::INT
               AND is_active;
            IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;

            IF v_mode_type = 'CREDIT' THEN
                IF v_bank_id IS NOT NULL OR p_customer_id IS NULL THEN
                    RAISE EXCEPTION 'Customer Udhar requires a customer and cannot use a bank account';
                END IF;
                v_credit_total := v_credit_total + v_split_amount;
            ELSE
                IF v_mode_type IN ('BANK','UPI','CHEQUE') THEN
                    IF v_bank_id IS NULL THEN RAISE EXCEPTION 'A bank account is required for this payment mode'; END IF;
                    SELECT linked_ledger_id INTO v_mode_ledger
                      FROM acc_company_bank
                     WHERE company_id=p_company_id AND account_id=v_bank_id
                       AND (p_bcode IS NULL OR bcode=p_bcode) AND is_active;
                ELSIF v_mode_type <> 'CASH' OR v_bank_id IS NOT NULL THEN
                    RAISE EXCEPTION 'Choose a supported payment mode and matching bank account';
                END IF;
                IF v_mode_ledger IS NULL THEN RAISE EXCEPTION 'A valid payment ledger is required'; END IF;
                v_paid_total := v_paid_total + v_split_amount;
                PERFORM fn_post_line(p_company_id,p_voucher_id,p_trip_date,v_mode_ledger,
                    'Dr',v_split_amount,NULL,NULL,NULL,'TRIP',
                    NULLIF(v_split.j->>'reference_no',''));
            END IF;

            INSERT INTO tbl_voucher_payment_split(
                company_id,voucher_id,payment_mode_id,bank_account_id,amount,
                reference_no,payment_date)
            VALUES(p_company_id,p_voucher_id,(v_split.j->>'payment_mode_id')::INT,
                v_bank_id,v_split_amount,NULLIF(v_split.j->>'reference_no',''),p_trip_date);
        END LOOP;

        IF v_paid_total + v_credit_total > p_trip_amount THEN
            RAISE EXCEPTION 'Trip payment splits exceed the trip amount';
        END IF;
        v_remaining := p_trip_amount - v_paid_total - v_credit_total;
        IF v_remaining > 0 THEN
            IF p_customer_id IS NULL THEN
                RAISE EXCEPTION 'Select a customer to record the remaining trip balance as Udhar';
            END IF;
            v_credit_total := v_credit_total + v_remaining;
            INSERT INTO tbl_voucher_payment_split(
                company_id,voucher_id,payment_mode_id,amount,payment_date)
            SELECT p_company_id,p_voucher_id,mode_id,v_remaining,p_trip_date
              FROM tbl_payment_mode
             WHERE company_id=p_company_id AND mode_type='CREDIT' AND is_active
             ORDER BY display_order,mode_id LIMIT 1;
            IF NOT FOUND THEN RAISE EXCEPTION 'Active Credit / Udhar payment mode is missing'; END IF;
        END IF;
        IF v_credit_total > 0 THEN
            PERFORM fn_post_line(p_company_id,p_voucher_id,p_trip_date,v_customer_ledger,
                'Dr',v_credit_total,NULL,NULL,NULL,'TRIP',p_remarks);
        END IF;
    END IF;

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_trip_date,
        fn_get_system_ledger(p_company_id, 'SYS_TRIP_INCOME'),
        'Cr', p_trip_amount, 'Vehicle Rental Income', NULL, p_vehicle_id, 'TRIP', p_remarks);

    IF COALESCE(p_driver_pay_amount, 0) > 0 AND p_driver_pay_status = 'PAID' THEN
        SELECT linked_ledger_id INTO v_cash_ledger
          FROM tbl_payment_mode
         WHERE company_id=p_company_id AND mode_type='CASH' AND is_active
         ORDER BY display_order,mode_id LIMIT 1;
        IF v_cash_ledger IS NULL THEN RAISE EXCEPTION 'Active Cash payment mode is missing'; END IF;
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_trip_date,
            fn_get_system_ledger(p_company_id,'SYS_EXP_DRIVER'),
            'Dr',p_driver_pay_amount,'DRIVER',NULL,p_vehicle_id,'TRIP',p_driver_name);
        PERFORM fn_post_line(p_company_id,p_voucher_id,p_trip_date,v_cash_ledger,
            'Cr',p_driver_pay_amount,NULL,NULL,NULL,'TRIP',p_driver_name);
        INSERT INTO tbl_vehicle_expense(
            company_id,vehicle_id,voucher_id,expense_date,expense_type,amount,remarks,
            payment_mode_id,driver_name)
        SELECT p_company_id,p_vehicle_id,p_voucher_id,p_trip_date,'DRIVER',
               p_driver_pay_amount,p_remarks,mode_id,NULLIF(btrim(p_driver_name),'')
          FROM tbl_payment_mode
         WHERE company_id=p_company_id AND mode_type='CASH' AND is_active
         ORDER BY display_order,mode_id LIMIT 1;
    END IF;

    PERFORM fn_post_finish(p_voucher_id, p_trip_amount, 0, 0, 0, 0, p_trip_amount, FALSE);
    UPDATE tbl_vehicle_trip
       SET paid_amount=v_paid_total,
           balance_due=v_credit_total,
           payment_status=CASE WHEN v_credit_total=0 THEN 'PAID'
                               WHEN v_paid_total=0 THEN 'UNPAID' ELSE 'PARTIAL' END
     WHERE company_id=p_company_id AND voucher_id=p_voucher_id;
END $$;

-- Vehicle running expense: FUEL, MAINTENANCE, INSURANCE, PERMIT, DRIVER, PUC, FITNESS, OTHER.
DROP PROCEDURE IF EXISTS usp_vehicle_expense_post(
    BIGINT,INT,INT,DATE,INT,TEXT,NUMERIC,INT,TEXT);
CREATE OR REPLACE PROCEDURE usp_vehicle_expense_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_expense_date DATE,
    IN    p_vehicle_id INT,
    IN    p_expense_type TEXT,
    IN    p_amount     NUMERIC,
    IN    p_pay_ledger_id INT,
    IN    p_remarks    TEXT DEFAULT NULL,
    IN    p_payment_mode_id INT DEFAULT NULL,
    IN    p_bank_account_id INT DEFAULT NULL,
    IN    p_driver_name TEXT DEFAULT NULL,
    IN    p_reference_no TEXT DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_fy INT; v_no TEXT; v_exp_ledger INT; v_payment_ledger INT;
        v_mode_type TEXT; v_mode_ledger INT;
BEGIN
    IF p_amount IS NULL OR p_amount <= 0 THEN RAISE EXCEPTION 'Expense amount must be positive'; END IF;
    IF p_expense_type NOT IN ('FUEL','MAINTENANCE','INSURANCE','PERMIT','DRIVER','PUC','FITNESS','OTHER') THEN
        RAISE EXCEPTION 'Invalid vehicle expense type %', p_expense_type;
    END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_fy := fn_get_fy_id(p_company_id, p_expense_date);
    IF NOT EXISTS (
        SELECT 1 FROM tbl_vehicle_master
         WHERE vehicle_id=p_vehicle_id AND company_id=p_company_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Active vehicle % not found', p_vehicle_id;
    END IF;
    v_payment_ledger := p_pay_ledger_id;
    IF p_payment_mode_id IS NOT NULL THEN
        SELECT mode_type,linked_ledger_id INTO v_mode_type,v_mode_ledger
          FROM tbl_payment_mode
         WHERE company_id=p_company_id AND mode_id=p_payment_mode_id AND is_active;
        IF NOT FOUND THEN RAISE EXCEPTION 'Choose an active payment mode'; END IF;
        IF v_mode_type IN ('BANK','UPI','CHEQUE') THEN
            IF p_bank_account_id IS NULL THEN RAISE EXCEPTION 'A bank account is required'; END IF;
            SELECT linked_ledger_id INTO v_payment_ledger
              FROM acc_company_bank
             WHERE company_id=p_company_id AND account_id=p_bank_account_id
               AND (p_bcode IS NULL OR bcode=p_bcode) AND is_active;
        ELSIF v_mode_type = 'CASH' THEN
            IF p_bank_account_id IS NOT NULL THEN RAISE EXCEPTION 'Cash does not use a bank account'; END IF;
            v_payment_ledger := v_mode_ledger;
        ELSE
            RAISE EXCEPTION 'Vehicle expenses must be paid by cash or bank';
        END IF;
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id=l.group_id
         WHERE l.ledger_id=v_payment_ledger AND l.company_id=p_company_id
           AND l.is_active AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
    ) THEN
        RAISE EXCEPTION 'An active cash/bank payment ledger is required';
    END IF;
    IF p_expense_type='DRIVER' AND NULLIF(btrim(p_driver_name),'') IS NULL THEN
        RAISE EXCEPTION 'Driver name is required for a driver expense';
    END IF;
    IF p_bank_account_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM acc_company_bank
         WHERE company_id=p_company_id AND account_id=p_bank_account_id
           AND (p_bcode IS NULL OR bcode=p_bcode) AND is_active
    ) THEN
        RAISE EXCEPTION 'Choose an active bank account';
    END IF;
    v_exp_ledger := fn_get_system_ledger(p_company_id, 'SYS_EXP_' || p_expense_type);

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'PAYMENT');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, vehicle_id, narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'PAYMENT', p_expense_date, 'DRAFT', 'NONE',
        p_vehicle_id, p_remarks, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    INSERT INTO tbl_vehicle_expense (company_id, vehicle_id, voucher_id, expense_date,
        expense_type, amount, remarks, payment_mode_id, bank_account_id, driver_name, reference_no)
    VALUES (p_company_id, p_vehicle_id, p_voucher_id, p_expense_date, p_expense_type, p_amount,
        p_remarks, p_payment_mode_id, p_bank_account_id, NULLIF(btrim(p_driver_name), ''),
        NULLIF(btrim(p_reference_no), ''));

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_expense_date, v_exp_ledger,
        'Dr', p_amount, p_expense_type, NULL, p_vehicle_id, 'EXPENSE', p_remarks);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_expense_date, v_payment_ledger,
        'Cr', p_amount, NULL, NULL, NULL, 'EXPENSE', p_reference_no);

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, p_amount, FALSE);
END $$;

-- Loan EMI: interest on the reducing balance, the rest reduces principal.
CREATE OR REPLACE PROCEDURE usp_loan_emi_post(
    INOUT p_voucher_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_loan_id    INT,
    IN    p_payment_date DATE,
    IN    p_pay_ledger_id INT,
    IN    p_penalty    NUMERIC DEFAULT 0,
    IN    p_payment_mode_id INT DEFAULT NULL,
    IN    p_reference  TEXT DEFAULT NULL,
    IN    p_remarks    TEXT DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_loan RECORD; v_fy INT; v_no TEXT;
    v_inst INT; v_interest NUMERIC; v_principal NUMERIC; v_paid NUMERIC;
    v_penalty NUMERIC := COALESCE(p_penalty, 0); v_new_out NUMERIC;
BEGIN
    IF COALESCE(p_penalty, 0) < 0 THEN RAISE EXCEPTION 'Penalty cannot be negative'; END IF;
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    SELECT * INTO v_loan FROM tbl_loanmaster
     WHERE loan_id = p_loan_id AND company_id = p_company_id FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Loan % not found', p_loan_id; END IF;
    IF v_loan.loan_status <> 'ACTIVE' THEN RAISE EXCEPTION 'Loan % is closed', p_loan_id; END IF;
    IF v_loan.paid_installments >= v_loan.total_installments THEN
        RAISE EXCEPTION 'All installments already paid';
    END IF;
    IF p_payment_date < v_loan.start_date THEN
        RAISE EXCEPTION 'Payment date cannot precede the loan start date';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM tbl_voucher_master
         WHERE loan_id=p_loan_id AND voucher_type='JOURNAL' AND voucher_status='POSTED'
    ) THEN
        RAISE EXCEPTION 'Loan must be disbursed before an EMI can be posted';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id=l.group_id
         WHERE l.ledger_id=p_pay_ledger_id AND l.company_id=p_company_id
           AND l.is_active AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
    ) THEN
        RAISE EXCEPTION 'An active cash/bank payment ledger is required';
    END IF;
    IF p_payment_mode_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_payment_mode
         WHERE mode_id=p_payment_mode_id AND company_id=p_company_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Active payment mode % not found for company %', p_payment_mode_id, p_company_id;
    END IF;
    v_fy := fn_get_fy_id(p_company_id, p_payment_date);

    v_inst      := v_loan.paid_installments + 1;
    v_interest  := fn_get_round2(v_loan.outstanding_principal * v_loan.interest_rate / 1200);
    v_principal := GREATEST(LEAST(fn_get_round2(v_loan.emi_amount - v_interest),
                                  v_loan.outstanding_principal), 0);
    IF v_inst = v_loan.total_installments THEN
        v_principal := v_loan.outstanding_principal;
    END IF;
    v_paid    := v_principal + v_interest + v_penalty;
    v_new_out := v_loan.outstanding_principal - v_principal;

    v_no := fn_get_next_voucher_no(p_company_id, v_fy, 'LOAN_EMI');
    INSERT INTO tbl_voucher_master (company_id, fy_id, voucher_no, voucher_type, voucher_date,
        voucher_status, party_type, payment_mode_id, vehicle_id, loan_id, reference_no,
        narration, created_by)
    VALUES (p_company_id, v_fy, v_no, 'LOAN_EMI', p_payment_date, 'DRAFT', 'NONE',
        p_payment_mode_id, v_loan.vehicle_id, p_loan_id, p_reference, p_remarks, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date, v_loan.principal_ledger_id,
        'Dr', v_principal, 'Loan Principal Repayment', NULL, NULL, 'EMI', p_remarks);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date, v_loan.interest_ledger_id,
        'Dr', v_interest, 'Loan Interest', NULL, v_loan.vehicle_id, 'EMI', p_remarks);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date,
        fn_get_system_ledger(p_company_id, 'SYS_LOAN_PENALTY'),
        'Dr', v_penalty, 'Loan Penalty', NULL, v_loan.vehicle_id, 'EMI', p_remarks);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date, p_pay_ledger_id,
        'Cr', v_paid, NULL, NULL, NULL, 'EMI', p_remarks);

    INSERT INTO tbl_emipartpayment_master (company_id, loan_id, voucher_id, installment_no,
        payment_date, paid_amount, principal_paid, interest_paid, penalty_amount,
        remaining_principal, payment_mode_id, reference_no, remarks)
    VALUES (p_company_id, p_loan_id, p_voucher_id, v_inst, p_payment_date, v_paid,
        v_principal, v_interest, v_penalty, v_new_out, p_payment_mode_id, p_reference, p_remarks);

    UPDATE tbl_loanmaster
       SET paid_installments     = v_inst,
           outstanding_principal = v_new_out,
           next_emi_date         = CASE WHEN v_inst >= total_installments OR v_new_out = 0 THEN NULL
                                        ELSE (start_date + make_interval(months => v_inst))::DATE END,
           loan_status           = CASE WHEN v_inst >= total_installments OR v_new_out = 0
                                        THEN 'CLOSED' ELSE 'ACTIVE' END
     WHERE loan_id = p_loan_id;

    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, v_paid, FALSE);
END $$;

-- Cancels a POSTED voucher. Removes postings and stock movements, reverses
-- loan EMI effects, and keeps the header row with status CANCELLED for audit.
CREATE OR REPLACE PROCEDURE usp_voucher_cancel(
    IN p_company_id INT,
    IN p_user_id    INT,
    IN p_voucher_id BIGINT,
    IN p_reason     TEXT DEFAULT NULL,
    IN p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v RECORD; e RECORD;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    SELECT * INTO v FROM tbl_voucher_master
     WHERE voucher_id = p_voucher_id AND company_id = p_company_id
       AND (p_bcode IS NULL OR bcode = p_bcode) FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Voucher % not found', p_voucher_id; END IF;
    IF v.voucher_status <> 'POSTED' THEN
        RAISE EXCEPTION 'Only POSTED vouchers can be cancelled (current: %)', v.voucher_status;
    END IF;
    IF EXISTS (SELECT 1 FROM tbl_bank_reconciliation r
                 JOIN wacc_tran w ON w.tran_id = r.matched_tran_id
                WHERE w.voucher_id = p_voucher_id) THEN
        RAISE EXCEPTION 'Voucher is bank-reconciled; unreconcile it first';
    END IF;

    IF v.voucher_type = 'LOAN_EMI' THEN
        SELECT * INTO e FROM tbl_emipartpayment_master WHERE voucher_id = p_voucher_id;
        IF FOUND THEN
            -- [FIX-1] next due date uses the count after the decrement
            UPDATE tbl_loanmaster
               SET paid_installments     = paid_installments - 1,
                   outstanding_principal = outstanding_principal + e.principal_paid,
                   loan_status           = 'ACTIVE',
                   next_emi_date         = (start_date + make_interval(months => paid_installments - 1))::DATE
             WHERE loan_id = v.loan_id;
            DELETE FROM tbl_emipartpayment_master WHERE emi_payment_id = e.emi_payment_id;
        END IF;
    END IF;

    DELETE FROM tbl_stock_tran WHERE voucher_id = p_voucher_id;
    DELETE FROM wacc_tran      WHERE voucher_id = p_voucher_id;

    UPDATE tbl_voucher_master
       SET voucher_status = 'CANCELLED',
           narration      = COALESCE(narration, '') || ' [CANCELLED: ' || COALESCE(p_reason, 'no reason') || ']',
           updated_by     = p_user_id,
           updated_at     = now()
     WHERE voucher_id = p_voucher_id;
END $$;

-- Stock adjustment in quantity only. Valuation is not posted to the ledger.
CREATE OR REPLACE PROCEDURE usp_stock_adjust_ins(
    INOUT p_stock_tran_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_item_id    INT,
    IN    p_adjust_date DATE,
    IN    p_qty        NUMERIC,
    IN    p_rate       NUMERIC DEFAULT NULL,
    IN    p_bcode      TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_bcode TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    IF p_qty IS NULL OR p_qty = 0 THEN RAISE EXCEPTION 'Adjustment quantity cannot be zero'; END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_item_master WHERE item_id = p_item_id AND company_id = p_company_id) THEN
        RAISE EXCEPTION 'Item % not found', p_item_id;
    END IF;
    IF p_qty < 0 AND fn_get_stock_on(p_company_id, p_item_id, DATE '9999-12-31', v_bcode) + p_qty < 0 THEN
        RAISE EXCEPTION 'Adjustment would make stock negative';
    END IF;

    INSERT INTO tbl_stock_tran (company_id, item_id, tran_date, tran_type, qty, rate)
    VALUES (p_company_id, p_item_id, p_adjust_date, 'ADJUST', p_qty, p_rate)
    RETURNING stock_tran_id INTO p_stock_tran_id;
END $$;

-- Matches a bank statement line to a book entry on the bank ledger.
CREATE OR REPLACE PROCEDURE usp_bank_reconcile_ins(
    INOUT p_recon_id BIGINT,
    IN    p_company_id INT,
    IN    p_user_id    INT,
    IN    p_bank_account_id INT,
    IN    p_statement_date DATE,
    IN    p_statement_ref TEXT,
    IN    p_statement_amount NUMERIC,
    IN    p_statement_drcr TEXT,
    IN    p_matched_tran_id BIGINT DEFAULT NULL,
    IN    p_remarks  TEXT DEFAULT NULL,
    IN    p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE v_bank_ledger INT; t RECORD;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    IF p_statement_date IS NULL OR p_statement_amount IS NULL OR p_statement_amount <= 0 OR
       p_statement_drcr IS NULL OR p_statement_drcr NOT IN ('Dr','Cr') THEN
        RAISE EXCEPTION 'Statement date, positive amount and valid Dr/Cr side are required';
    END IF;
    SELECT linked_ledger_id INTO v_bank_ledger FROM acc_company_bank
     WHERE account_id = p_bank_account_id AND company_id = p_company_id AND is_active
       AND (p_bcode IS NULL OR bcode = p_bcode);
    IF v_bank_ledger IS NULL THEN RAISE EXCEPTION 'Bank account % not found', p_bank_account_id; END IF;

    IF p_matched_tran_id IS NOT NULL THEN
        SELECT * INTO t FROM wacc_tran
         WHERE tran_id = p_matched_tran_id AND company_id = p_company_id
           AND (p_bcode IS NULL OR bcode = p_bcode);
        IF NOT FOUND THEN RAISE EXCEPTION 'Book entry % not found', p_matched_tran_id; END IF;
        IF t.ledger_id <> v_bank_ledger THEN RAISE EXCEPTION 'Book entry is not on this bank ledger'; END IF;
        IF t.amount <> p_statement_amount OR
           p_statement_drcr <> (CASE WHEN t.dr_cr = 'Dr' THEN 'Cr' ELSE 'Dr' END) THEN
            RAISE EXCEPTION 'Statement line amount or bank-side Dr/Cr does not match the book entry';
        END IF;
    END IF;

    INSERT INTO tbl_bank_reconciliation (company_id, bank_account_id, statement_date, statement_ref,
        statement_amount, statement_drcr, matched_tran_id, reconciled_on, remarks)
    VALUES (p_company_id, p_bank_account_id, p_statement_date, p_statement_ref,
        p_statement_amount, p_statement_drcr, p_matched_tran_id,
        CASE WHEN p_matched_tran_id IS NOT NULL THEN CURRENT_DATE END, p_remarks)
    RETURNING recon_id INTO p_recon_id;

    IF p_matched_tran_id IS NOT NULL THEN
        UPDATE acc_company_bank
           SET last_reconciled_date = GREATEST(COALESCE(last_reconciled_date, p_statement_date), p_statement_date)
         WHERE account_id = p_bank_account_id;
    END IF;
END $$;

-- Match a previously imported or entered statement line to a bank-book entry.
CREATE OR REPLACE PROCEDURE usp_bank_match_ins(
    IN p_recon_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_matched_tran_id BIGINT,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE r tbl_bank_reconciliation%ROWTYPE; v_bank_ledger INT; t RECORD;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    SELECT * INTO r FROM tbl_bank_reconciliation
     WHERE recon_id = p_recon_id AND company_id = p_company_id
      AND (p_bcode IS NULL OR bcode = p_bcode)
     FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Statement line % not found', p_recon_id; END IF;
    IF r.matched_tran_id IS NOT NULL THEN RAISE EXCEPTION 'Statement line is already matched'; END IF;

    SELECT linked_ledger_id INTO v_bank_ledger FROM acc_company_bank
     WHERE account_id = r.bank_account_id AND company_id = p_company_id AND is_active
       AND (p_bcode IS NULL OR bcode = p_bcode);
    IF v_bank_ledger IS NULL THEN RAISE EXCEPTION 'Active bank account not found'; END IF;

    SELECT * INTO t FROM wacc_tran
     WHERE tran_id = p_matched_tran_id AND company_id = p_company_id
      AND (p_bcode IS NULL OR bcode = p_bcode)
     FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Book entry % not found', p_matched_tran_id; END IF;
    IF t.ledger_id <> v_bank_ledger THEN RAISE EXCEPTION 'Book entry is not on this bank ledger'; END IF;
    IF t.amount <> r.statement_amount OR
       r.statement_drcr <> (CASE WHEN t.dr_cr = 'Dr' THEN 'Cr' ELSE 'Dr' END) THEN
        RAISE EXCEPTION 'Statement line amount or bank-side Dr/Cr does not match the book entry';
    END IF;

    UPDATE tbl_bank_reconciliation
       SET matched_tran_id = p_matched_tran_id, reconciled_on = CURRENT_DATE
     WHERE recon_id = p_recon_id;
    UPDATE acc_company_bank
       SET last_reconciled_date = GREATEST(COALESCE(last_reconciled_date, r.statement_date), r.statement_date)
     WHERE account_id = r.bank_account_id AND company_id = p_company_id
       AND (p_bcode IS NULL OR bcode = p_bcode);
END $$;

-- Remove a match without deleting the original statement line.
CREATE OR REPLACE PROCEDURE usp_bank_match_del(
    IN p_recon_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE r tbl_bank_reconciliation%ROWTYPE;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    SELECT * INTO r FROM tbl_bank_reconciliation
     WHERE recon_id = p_recon_id AND company_id = p_company_id
      AND (p_bcode IS NULL OR bcode = p_bcode)
     FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Statement line % not found', p_recon_id; END IF;
    IF r.matched_tran_id IS NULL THEN RAISE EXCEPTION 'Statement line is not matched'; END IF;

    UPDATE tbl_bank_reconciliation
       SET matched_tran_id = NULL, reconciled_on = NULL
     WHERE recon_id = p_recon_id;
    UPDATE acc_company_bank
       SET last_reconciled_date = (
           SELECT MAX(statement_date) FROM tbl_bank_reconciliation
            WHERE bank_account_id = r.bank_account_id AND matched_tran_id IS NOT NULL
              AND (p_bcode IS NULL OR bcode = p_bcode))
     WHERE account_id = r.bank_account_id AND company_id = p_company_id
       AND (p_bcode IS NULL OR bcode = p_bcode);
END $$;

CREATE OR REPLACE PROCEDURE usp_stock_entry_post(
    INOUT p_stock_entry_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_entry_date DATE,
    IN p_entry_type TEXT,
    IN p_reason TEXT,
    IN p_remarks TEXT,
    IN p_items JSONB,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_entry_no TEXT;
    v_fy INT;
    el RECORD;
    v_line_id BIGINT;
    v_bcode TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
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
            IF fn_get_stock_on(p_company_id, el.item_id, p_entry_date, v_bcode) < el.qty THEN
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
            company_id, bcode, item_id, stock_entry_line_id, tran_date, tran_type, qty, rate,
            cost_rate,cost_value)
        VALUES (
            p_company_id,v_bcode,el.item_id,v_line_id,p_entry_date,p_entry_type,
            CASE WHEN p_entry_type='IN' THEN el.qty ELSE -el.qty END,el.rate,
            CASE WHEN p_entry_type='IN' THEN el.rate
                 ELSE fn_item_avg_cost(p_company_id,el.item_id,v_bcode,p_entry_date) END,
            ROUND(ABS(el.qty)*
            CASE WHEN p_entry_type='IN' THEN el.rate
                 ELSE fn_item_avg_cost(p_company_id,el.item_id,v_bcode,p_entry_date) END,2));
    END LOOP;
END $$;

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
    IN p_is_active BOOLEAN DEFAULT TRUE,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_ledger_id INT;
    v_group_id INT;
    v_partner_code TEXT;
    v_fy INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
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
           SET partner_name = btrim(p_partner_name),
               father_name = NULLIF(btrim(p_father_name), ''),
               address = NULLIF(btrim(p_address), ''),
               mobile_no = NULLIF(btrim(p_mobile_no), ''),
               email = NULLIF(btrim(p_email), ''),
               photo_path = CASE WHEN p_photo_path IS NULL
                                 THEN photo_path ELSE NULLIF(btrim(p_photo_path), '') END,
               icard_no = NULLIF(btrim(p_icard_no), ''),
               icard_valid_till = p_icard_valid_till,
               is_active = p_is_active
         WHERE partner_id = p_partner_id AND company_id = p_company_id;
        UPDATE acc_ledger
           SET ledger_name = btrim(p_partner_name), is_active = p_is_active
         WHERE ledger_id = v_ledger_id AND company_id = p_company_id;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_partner_investment_post(
    INOUT p_investment_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_partner_id INT,
    IN p_investment_date DATE,
    IN p_amount NUMERIC,
    IN p_payment_mode_id INT DEFAULT NULL,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_remarks TEXT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_partner_ledger INT;
    v_settlement_ledger INT;
    v_mode_ledger INT;
    v_bank_ledger INT;
    v_fy INT;
    v_voucher_no TEXT;
    v_voucher_id BIGINT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    IF p_amount IS NULL OR p_amount <= 0 THEN
        RAISE EXCEPTION 'Investment amount must be positive';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_user_master
                    WHERE user_id = p_user_id AND company_id = p_company_id
                      AND is_active AND NOT islock) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;

    SELECT p.linked_ledger_id INTO v_partner_ledger
      FROM tbl_partner_master p
      JOIN acc_ledger l ON l.ledger_id = p.linked_ledger_id AND l.company_id = p.company_id
      JOIN acc_account_group g ON g.group_id = l.group_id AND g.company_id = p.company_id
     WHERE p.partner_id = p_partner_id AND p.company_id = p_company_id AND p.is_active
       AND g.group_name = 'Capital Account';
    IF v_partner_ledger IS NULL THEN
        RAISE EXCEPTION 'Active partner % with a Capital Account ledger was not found', p_partner_id;
    END IF;

    IF p_bank_account_id IS NOT NULL THEN
        SELECT linked_ledger_id INTO v_bank_ledger
          FROM acc_company_bank
         WHERE account_id = p_bank_account_id AND company_id = p_company_id
           AND (p_bcode IS NULL OR bcode = p_bcode) AND is_active;
        IF v_bank_ledger IS NULL THEN
            RAISE EXCEPTION 'Active bank account % was not found', p_bank_account_id;
        END IF;
    END IF;
    IF p_payment_mode_id IS NOT NULL THEN
        SELECT linked_ledger_id INTO v_mode_ledger
          FROM tbl_payment_mode
         WHERE mode_id = p_payment_mode_id AND company_id = p_company_id AND is_active
           AND mode_type <> 'CREDIT';
        IF v_mode_ledger IS NULL THEN
            RAISE EXCEPTION 'Active cash/bank payment mode % was not found', p_payment_mode_id;
        END IF;
    END IF;
    IF v_bank_ledger IS NOT NULL AND v_mode_ledger IS NOT NULL
       AND v_bank_ledger <> v_mode_ledger THEN
        RAISE EXCEPTION 'Payment mode and bank account must use the same ledger';
    END IF;
    v_settlement_ledger := COALESCE(v_bank_ledger, v_mode_ledger,
                                    fn_get_system_ledger(p_company_id, 'SYS_CASH'));
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id = l.group_id
         WHERE l.ledger_id = v_settlement_ledger AND l.company_id = p_company_id
           AND l.is_active AND g.company_id = p_company_id
           AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
    ) THEN
        RAISE EXCEPTION 'Investment settlement must use an active cash or bank ledger';
    END IF;

    v_fy := fn_get_fy_id(p_company_id, p_investment_date);
    v_voucher_no := fn_get_next_voucher_no(p_company_id, v_fy, 'JOURNAL');
    INSERT INTO tbl_voucher_master (
        company_id, fy_id, voucher_no, voucher_type, voucher_date, voucher_status,
        party_type, payment_mode_id, bank_account_id, narration, created_by)
    VALUES (
        p_company_id, v_fy, v_voucher_no, 'JOURNAL', p_investment_date, 'DRAFT',
        'NONE', p_payment_mode_id, p_bank_account_id,
        COALESCE(NULLIF(btrim(p_remarks), ''), 'Partner investment'), p_user_id)
    RETURNING voucher_id INTO v_voucher_id;

    PERFORM fn_post_line(p_company_id, v_voucher_id, p_investment_date,
        v_settlement_ledger, 'Dr', p_amount, 'Partner Investment', NULL, NULL,
        'VOUCHER_LINE', p_remarks);
    PERFORM fn_post_line(p_company_id, v_voucher_id, p_investment_date,
        v_partner_ledger, 'Cr', p_amount, 'Partner Investment', NULL, NULL,
        'VOUCHER_LINE', p_remarks);
    PERFORM fn_post_finish(v_voucher_id, 0, 0, 0, 0, 0, p_amount, FALSE);

    INSERT INTO tbl_partner_investment (
        company_id, partner_id, investment_date, amount, bank_account_id,
        payment_mode_id, voucher_id, remarks, created_by)
    VALUES (
        p_company_id, p_partner_id, p_investment_date, p_amount, p_bank_account_id,
        p_payment_mode_id, v_voucher_id, NULLIF(btrim(p_remarks), ''), p_user_id)
    RETURNING investment_id INTO p_investment_id;
END $$;

CREATE OR REPLACE PROCEDURE usp_salary_generate(
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_month DATE,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_month DATE;
    v_month_days INT;
    v_inserted INT;
    v_bcode TEXT;
    v_branch_id INT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    SELECT branch_id INTO v_branch_id
      FROM tbl_branch_master
     WHERE company_id = p_company_id AND bcode = v_bcode;
    IF p_month IS NULL THEN RAISE EXCEPTION 'Salary month is required'; END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_user_master
                    WHERE user_id = p_user_id AND company_id = p_company_id
                      AND is_active AND NOT islock) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;

    v_month := date_trunc('month', p_month)::DATE;
    v_month_days := extract(day FROM (v_month + INTERVAL '1 month - 1 day'))::INT;
    IF EXISTS (SELECT 1 FROM tbl_salary_slip
                WHERE company_id = p_company_id AND bcode = v_bcode
                  AND period_month = v_month) THEN
        RAISE EXCEPTION 'Salary slips for % have already been generated', v_month;
    END IF;

    WITH attendance AS (
        SELECT e.employee_id,
               sum(CASE a.status WHEN 'PRESENT' THEN 1.0
                                 WHEN 'HALF_DAY' THEN 0.5 ELSE 0.0 END)::NUMERIC(5,2) AS days_present
          FROM tbl_employee_master e
          JOIN tbl_attendance_daily a
            ON a.employee_id = e.employee_id AND a.company_id = e.company_id
         WHERE e.company_id = p_company_id AND e.is_active
           AND e.branch_id = v_branch_id
           AND a.bcode = v_bcode
           AND a.att_date >= v_month
           AND a.att_date < v_month + INTERVAL '1 month'
         GROUP BY e.employee_id
        HAVING sum(CASE a.status WHEN 'PRESENT' THEN 1.0
                                 WHEN 'HALF_DAY' THEN 0.5 ELSE 0.0 END) > 0
    ),
    eligible AS (
        SELECT a.employee_id, a.days_present, s.gross_salary, s.deduction
          FROM attendance a
          JOIN LATERAL (
              SELECT es.gross_salary, es.deduction
                FROM tbl_employee_salary es
               WHERE es.employee_id = a.employee_id
                 AND es.company_id = p_company_id
                 AND es.bcode = v_bcode
                 AND es.effective_from <= v_month + INTERVAL '1 month - 1 day'
               ORDER BY es.effective_from DESC
               LIMIT 1
          ) s ON TRUE
    )
    INSERT INTO tbl_salary_slip (
        company_id, employee_id, period_month, days_present, gross_salary,
        deductions, net_salary, status, generated_by)
    SELECT p_company_id, e.employee_id, v_month, e.days_present,
           round(e.gross_salary * e.days_present / v_month_days, 2),
           round(e.deduction * e.days_present / v_month_days, 2),
           round(e.gross_salary * e.days_present / v_month_days, 2)
             - round(e.deduction * e.days_present / v_month_days, 2),
           'GENERATED', p_user_id
      FROM eligible e;
    GET DIAGNOSTICS v_inserted = ROW_COUNT;
    IF v_inserted = 0 THEN
        RAISE EXCEPTION 'No active employees with payable attendance and salary structure for %', v_month;
    END IF;
END $$;

CREATE OR REPLACE PROCEDURE usp_salary_payment_post(
    INOUT p_voucher_id BIGINT,
    IN p_company_id INT,
    IN p_user_id INT,
    IN p_slip_id BIGINT,
    IN p_payment_date DATE,
    IN p_payment_mode_id INT,
    IN p_bank_account_id INT DEFAULT NULL,
    IN p_bcode TEXT DEFAULT NULL)
LANGUAGE plpgsql AS $$
DECLARE
    v_slip tbl_salary_slip%ROWTYPE;
    v_employee_name TEXT;
    v_mode_ledger INT;
    v_mode_type TEXT;
    v_bank_ledger INT;
    v_settlement_ledger INT;
    v_salary_ledger INT;
    v_fy INT;
    v_voucher_no TEXT;
    v_bcode TEXT;
BEGIN
    PERFORM set_config('app.user_id', p_user_id::TEXT, TRUE);
    PERFORM set_config('app.branch_bcode', COALESCE(p_bcode, ''), TRUE);
    v_bcode := fn_resolve_user_bcode(p_company_id, p_user_id, p_bcode);
    IF p_payment_date IS NULL THEN RAISE EXCEPTION 'Payment date is required'; END IF;
    IF NOT EXISTS (SELECT 1 FROM tbl_user_master
                    WHERE user_id = p_user_id AND company_id = p_company_id
                      AND is_active AND NOT islock) THEN
        RAISE EXCEPTION 'Active user % does not belong to company %', p_user_id, p_company_id;
    END IF;

    SELECT * INTO v_slip
      FROM tbl_salary_slip
      WHERE slip_id = p_slip_id AND company_id = p_company_id AND bcode = v_bcode
     FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Salary slip % not found', p_slip_id; END IF;
    IF v_slip.status <> 'GENERATED' THEN
        RAISE EXCEPTION 'Salary slip % is not awaiting payment', p_slip_id;
    END IF;
    IF v_slip.net_salary <= 0 THEN
        RAISE EXCEPTION 'Salary slip % has no payable amount', p_slip_id;
    END IF;
    SELECT full_name INTO v_employee_name
      FROM tbl_employee_master
     WHERE employee_id = v_slip.employee_id AND company_id = p_company_id;
    IF v_employee_name IS NULL THEN RAISE EXCEPTION 'Salary employee was not found'; END IF;

    SELECT linked_ledger_id, mode_type INTO v_mode_ledger, v_mode_type
      FROM tbl_payment_mode
     WHERE mode_id = p_payment_mode_id AND company_id = p_company_id AND is_active;
    IF v_mode_ledger IS NULL OR v_mode_type = 'CREDIT' THEN
        RAISE EXCEPTION 'Active cash/bank payment mode % was not found', p_payment_mode_id;
    END IF;
    IF p_bank_account_id IS NOT NULL THEN
        SELECT linked_ledger_id INTO v_bank_ledger
          FROM acc_company_bank
         WHERE account_id = p_bank_account_id AND company_id = p_company_id
           AND bcode = v_bcode AND is_active;
        IF v_bank_ledger IS NULL THEN
            RAISE EXCEPTION 'Active bank account % was not found', p_bank_account_id;
        END IF;
        IF v_mode_type NOT IN ('BANK','UPI','CHEQUE') OR v_bank_ledger <> v_mode_ledger THEN
            RAISE EXCEPTION 'Selected payment mode and bank account do not match';
        END IF;
    END IF;
    v_settlement_ledger := COALESCE(v_bank_ledger, v_mode_ledger);
    IF NOT EXISTS (
        SELECT 1 FROM acc_ledger l
        JOIN acc_account_group g ON g.group_id = l.group_id
         WHERE l.ledger_id = v_settlement_ledger AND l.company_id = p_company_id
           AND l.is_active AND g.company_id = p_company_id
           AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
    ) THEN
        RAISE EXCEPTION 'Salary settlement must use an active cash or bank ledger';
    END IF;

    v_salary_ledger := fn_get_system_ledger(p_company_id, 'SYS_EXP_SALARY');
    v_fy := fn_get_fy_id(p_company_id, p_payment_date);
    v_voucher_no := fn_get_next_voucher_no(p_company_id, v_fy, 'PAYMENT');
    INSERT INTO tbl_voucher_master (
        company_id, fy_id, voucher_no, voucher_type, voucher_date, voucher_status,
        party_type, payment_mode_id, bank_account_id, narration, created_by)
    VALUES (
        p_company_id, v_fy, v_voucher_no, 'PAYMENT', p_payment_date, 'DRAFT',
        'NONE', p_payment_mode_id, p_bank_account_id,
        'Salary payment - ' || v_employee_name, p_user_id)
    RETURNING voucher_id INTO p_voucher_id;

    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date, v_salary_ledger,
        'Dr', v_slip.net_salary, 'Salary Expense', NULL, NULL, 'VOUCHER_LINE',
        'Salary payment - ' || v_employee_name);
    PERFORM fn_post_line(p_company_id, p_voucher_id, p_payment_date, v_settlement_ledger,
        'Cr', v_slip.net_salary, NULL, NULL, NULL, 'VOUCHER_LINE',
        'Salary payment - ' || v_employee_name);
    PERFORM fn_post_finish(p_voucher_id, 0, 0, 0, 0, 0, v_slip.net_salary, FALSE);

    INSERT INTO tbl_salary_payment (
        company_id, slip_id, payment_date, amount, bank_account_id,
        payment_mode_id, voucher_id, created_by)
    VALUES (
        p_company_id, p_slip_id, p_payment_date, v_slip.net_salary,
        p_bank_account_id, p_payment_mode_id, p_voucher_id, p_user_id);
    UPDATE tbl_salary_slip SET status = 'PAID'
     WHERE slip_id = p_slip_id AND company_id = p_company_id;
END $$;


-- =====================================================================
-- END OF sp.txt  (next: data.txt)
-- =====================================================================
