-- =====================================================================
-- BizLedger ERP - TEST SEED DATA
-- File order: 4 of 4 (table.txt, fn.txt, sp.txt, data.txt)
-- Creates company 1 with a test admin, menus, masters, stock, and a
-- balanced intra-state GST sale.
-- =====================================================================

CREATE EXTENSION IF NOT EXISTS pgcrypto;

DO $$
DECLARE
    v_company    INT;
    v_user       INT;
    v_fy         INT;
    v_customer   INT;
    v_vendor     INT;
    v_tax18      INT;
    v_item       INT;
    v_cash       INT;
    v_bank_mode  INT;
    v_customer_ledger INT;
    v_vendor_ledger   INT;
    v_bank       INT;
    v_bank_ledger INT;
    v_sale       BIGINT;
    v_sample_sale BIGINT;
    v_stock      BIGINT;
    v_branch     INT;
    v_user_type  INT;
    v_designation INT;
    v_department INT;
    v_category   INT;
    v_partner    INT;
    v_partner_ledger INT;
    v_investment BIGINT;
BEGIN
    INSERT INTO tbl_company_profile (
        company_name, mailing_name, company_short_name, address, country,
        pincode, telephone_no, website, company_email, company_owner_name,
        company_mobile_no, company_establish_date, books_beginning_from,
        financial_year_from, financial_year_label, business_type_label, is_active
    ) VALUES (
        'Demo Trading Pvt Ltd', 'Demo Trading Pvt Ltd', 'TTT',
        'Test Address, Bengaluru', 'India', '560001', '9999999999',
        'https://example.com', 'accounts@example.com', 'Test Owner', '9999999999',
        DATE '2026-04-01', DATE '2026-04-01', DATE '2026-04-01',
        '26-27', 'Fish Feed Trading', TRUE
    )
    RETURNING company_id INTO v_company;

    INSERT INTO tbl_company_details (
        company_id, gstin_uin, pan_no, state_name, state_code,
        authorised_signatory_name, invoice_footer_note
    ) VALUES (
        v_company, '29ABCDE1234F1Z5', 'ABCDE1234F', 'Karnataka', '29',
        'Test Owner',
        'Thank you for your business.'
    );

    INSERT INTO tbl_user_master (
        company_id, user_name, full_name, user_role, islock, user_rank, is_active
    ) VALUES (
        v_company, 'admin', 'System Administrator', 'ADMIN', FALSE, 100, TRUE
    )
    RETURNING user_id INTO v_user;

    INSERT INTO pass_master (user_id, password_text)
    VALUES (v_user, 'Admin@123');

    CALL usp_company_setup(
        v_fy, v_company, v_user, '26-27',
        DATE '2026-04-01', DATE '2027-03-31'
    );

    INSERT INTO tbl_godown_master (company_id, godown_name, is_default)
    VALUES (v_company, 'Main Location', TRUE);

    INSERT INTO acc_account_group (
        company_id, group_name, parent_primary, nature, affects_gross_profit, is_system
    )
    SELECT v_company, p.group_name, p.group_name, p.nature, p.affects_gross_profit, TRUE
      FROM (VALUES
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
     WHERE g.company_id = v_company
       AND g.group_name = p.group_name;

    UPDATE tbl_branch_master
       SET address = 'Test Address, Bengaluru'
     WHERE company_id = v_company AND branch_name = 'Head Office'
    RETURNING branch_id INTO v_branch;

    INSERT INTO tbl_user_type_master (company_id, type_name, is_active)
    VALUES (v_company, 'Administrator', TRUE)
    RETURNING user_type_id INTO v_user_type;

    INSERT INTO tbl_designation_master (company_id, designation_name, is_active)
    VALUES (v_company, 'Administrator', TRUE)
    RETURNING designation_id INTO v_designation;

    INSERT INTO tbl_department_master (company_id, department_name, is_active)
    VALUES (v_company, 'Administration', TRUE)
    RETURNING department_id INTO v_department;

    UPDATE tbl_user_master
       SET branch_id = v_branch,
           user_type_id = v_user_type,
           designation_id = v_designation
     WHERE user_id = v_user AND company_id = v_company;

    INSERT INTO acc_tax_rate_master (
        company_id, tax_type_label, gst_rate, cgst_rate, sgst_rate, igst_rate
    ) VALUES (
        v_company, 'GST 18%', 18.00, 9.00, 9.00, 18.00
    )
    RETURNING tax_rate_id INTO v_tax18;

    INSERT INTO acc_tax_rate_master (
        company_id, tax_type_label, gst_rate, cgst_rate, sgst_rate, igst_rate
    ) VALUES (
        v_company, 'GST 5%', 5.00, 2.50, 2.50, 5.00
    );

    INSERT INTO acc_tax_rate_master (
        company_id, tax_type_label, gst_rate, cgst_rate, sgst_rate, igst_rate
    ) VALUES
        (v_company, 'GST 0%', 0.00, 0.00, 0.00, 0.00),
        (v_company, 'GST 12%', 12.00, 6.00, 6.00, 12.00),
        (v_company, 'GST 28%', 28.00, 14.00, 14.00, 28.00);

    INSERT INTO tbl_manu (menu_name, menu_api_endpoint, menu_icon, manu_code, menu_upper_code, display_order)
    VALUES
        ('Admin', NULL, 'bi-gear', 10, 0, 10),
        ('Item Master', NULL, 'bi-box-seam', 20, 0, 20),
        ('Partner', NULL, 'bi-people', 30, 0, 30),
        ('Distributor', NULL, 'bi-person-lines-fill', 40, 0, 40),
        ('Vendor', NULL, 'bi-truck', 50, 0, 50),
        ('Stocks', NULL, 'bi-boxes', 60, 0, 60),
        ('Purchase', NULL, 'bi-cart', 70, 0, 70),
        ('Sale', NULL, 'bi-receipt', 80, 0, 80),
        ('Accounts', NULL, 'bi-calculator', 90, 0, 90),
        ('Car Management', NULL, 'bi-car-front', 100, 0, 100),
        ('Reports', NULL, 'bi-bar-chart-line', 110, 0, 110),
        ('HRM', NULL, 'bi-person-badge', 120, 0, 120),
        ('Company Info', '/Master/Company/Setup', NULL, NULL, 10, 1),
        ('Voucher Numbering', '/Admin/CodeSequence/Index', NULL, NULL, 10, 2),
        ('User Master', '/Master/Users/Index', NULL, NULL, 10, 3),
        ('Menu Permission', '/Master/Users/MenuPermissions', NULL, NULL, 10, 4),
        ('Branch Master', '/Admin/Branch/Index', NULL, NULL, 10, 5),
        ('UserType Master', '/Admin/UserType/Index', NULL, NULL, 10, 6),
        ('Designation Master', '/Admin/Designation/Index', NULL, NULL, 10, 7),
        ('Bank Account', '/Master/Masters/Index?section=bank', NULL, NULL, 10, 8),
        ('Ledger', '/Master/Masters/Index?section=ledger', NULL, NULL, 10, 9),
        ('Group', '/Admin/AccountsGroup/Index', NULL, NULL, 10, 10),
        ('Password Master', '/Master/Users/Passwords', NULL, NULL, 10, 11),
        ('Portfolio', '/Admin/Portfolio/Index', NULL, NULL, 10, 13),
        ('Category', '/Item/Category/Index', NULL, NULL, 20, 1),
        ('SubCategory', '/Item/SubCategory/Index', NULL, NULL, 20, 2),
        ('Product', '/Item/Product/Index', NULL, NULL, 20, 3),
        ('Raw Materials', '/Item/RawMaterial/Index', NULL, NULL, 20, 4),
        ('Bill of Materials', '/Item/ProductRawMaterial/Index', NULL, NULL, 20, 5),
        ('Company Jar Stock', '/Item/JarStock/Index', NULL, NULL, 20, 6),
        ('Add Partner', '/Partner/Partner/Index', NULL, NULL, 30, 1),
        ('Partner ICard Print', '/Partner/Partner/ICard', NULL, NULL, 30, 2),
        ('Partner Investment', '/Partner/Partner/Investment', NULL, NULL, 30, 3),
        ('Add Distributor', '/Distributor/Party/Index', NULL, NULL, 40, 1),
        ('Distributor ICard Print', '/Distributor/Party/ICard', NULL, NULL, 40, 2),
        ('Add Vendor', '/Vendor/Party/Index', NULL, NULL, 50, 1),
        ('Stock Journal', '/Stocks/Stock/Entry', NULL, NULL, 60, 1),
        ('Stock Journal Register', '/Stocks/Stock/Index', NULL, NULL, 60, 2),
        ('Purchase Voucher', '/Billing/Bill/Create?billType=PURCHASE', NULL, NULL, 70, 1),
        ('Purchase Register', '/Billing/Bill/Index?billType=PURCHASE', NULL, NULL, 70, 2),
        ('Sales Voucher', '/Billing/Bill/Create?billType=SALE', NULL, NULL, 80, 1),
        ('Sales Register', '/Billing/Bill/Index?billType=SALE', NULL, NULL, 80, 2),
        ('Receipt', '/Accounting/Voucher/Create?voucherType=RECEIPT', NULL, NULL, 90, 1),
        ('Payment', '/Accounting/Voucher/Create?voucherType=PAYMENT', NULL, NULL, 90, 2),
        ('Bank Deposit Entry', '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Deposit%20Entry', NULL, NULL, 90, 3),
        ('Bank Withdrawal Entry', '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry', NULL, NULL, 90, 4),
        ('Journal', '/Accounting/Voucher/Create?voucherType=JOURNAL', NULL, NULL, 90, 5),
        ('Trial Balance', '/Reports/Reports/Index?ReportType=trial-balance', NULL, NULL, 90, 6),
        ('Ledger Report', '/Reports/Reports/Index?ReportType=ledger', NULL, NULL, 90, 7),
        ('Cash Book', '/Reports/Reports/Index?ReportType=cash-book', NULL, NULL, 90, 8),
        ('Bank Book', '/Reports/Reports/Index?ReportType=bank-book', NULL, NULL, 90, 9),
        ('Day Book', '/Reports/Reports/Index?ReportType=day-book', NULL, NULL, 90, 10),
        ('Profit And Loss', '/Reports/Reports/Index?ReportType=profit-loss', NULL, NULL, 90, 11),
        ('Balance Sheet', '/Reports/Reports/Index?ReportType=balance-sheet', NULL, NULL, 90, 12),
        ('Car Master', '/Fleet/Fleet/Index', NULL, NULL, 100, 1),
        ('Car Trip', '/Fleet/Fleet/Trips', NULL, NULL, 100, 2),
        ('Car Expense', '/Fleet/Fleet/Expenses', NULL, NULL, 100, 3),
        ('Car Loan Master', '/Loans/Loan/Index', NULL, NULL, 100, 4),
        ('Car Loan EMI', '/Loans/Loan/EmiList', NULL, NULL, 100, 5),
        ('Car Profitability', '/Fleet/Fleet/Profitability', NULL, NULL, 100, 6),
        ('Car Compliance', '/Fleet/Fleet/Compliance', NULL, NULL, 100, 7),
        ('Stock Availability Report', '/Reports/StockAvailability/Index', NULL, NULL, 110, 1),
        ('Sale Entry Report', '/Reports/SaleRegister/Index', NULL, NULL, 110, 2),
        ('Sales Daily Report', '/Reports/SalesDaily/Index', NULL, NULL, 110, 3),
        ('Partner Investment Report', '/Reports/PartnerInvestment/Index', NULL, NULL, 110, 4),
        ('Department Master', '/HRM/Department/Index', NULL, NULL, 120, 1),
        ('Designation Master', '/HRM/Designation/Index', NULL, NULL, 120, 2),
        ('Employee Registration', '/HRM/Employee/Index', NULL, NULL, 120, 3),
        ('Employee Salary', '/HRM/Salary/Index', NULL, NULL, 120, 4),
        ('In Out Time', '/HRM/Attendance/Punches', NULL, NULL, 120, 5),
        ('Salary Generate', '/HRM/Salary/Generate', NULL, NULL, 120, 6),
        ('Salary Payment', '/HRM/Salary/Payments', NULL, NULL, 120, 7),
        ('Attendance', '/HRM/Attendance/Index', NULL, NULL, 120, 8);

    INSERT INTO tbl_user_accesstype_master (
        company_id, user_id, menu_id,
        can_add, can_update, can_delete, can_export, can_approve
    )
    SELECT v_company, v_user, menu_id, TRUE, TRUE, TRUE, TRUE, TRUE
    FROM tbl_manu;

    INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
    SELECT v_company, v_user, menu_id, TRUE
    FROM tbl_manu;

    INSERT INTO tbl_user_type_menupermission (
        company_id, user_type_id, menu_id,
        can_view, can_add, can_update, can_delete, can_export, can_approve
    )
    SELECT v_company, v_user_type, menu_id, TRUE, TRUE, TRUE, TRUE, TRUE, TRUE
    FROM tbl_manu
    ON CONFLICT (company_id, user_type_id, menu_id) DO NOTHING;

    SELECT fn_get_system_ledger(v_company, 'SYS_CASH') INTO v_cash;

    INSERT INTO tbl_payment_mode (
        company_id, mode_name, mode_type, linked_ledger_id, is_active, display_order
    ) VALUES (
        v_company, 'Cash', 'CASH', v_cash, TRUE, 10
    );

    INSERT INTO acc_ledger (
        company_id, ledger_name, ledger_code, group_id, is_active
    )
    SELECT v_company, 'Test Bank Account', 'BANK_MAIN',
           g.group_id, TRUE
      FROM acc_account_group g
     WHERE g.company_id = v_company
       AND g.group_name = 'Bank Accounts'
    RETURNING ledger_id INTO v_bank_ledger;

    INSERT INTO acc_company_bank (
        company_id, bank_name, branch_name, account_no, ifsc_code,
        bank_account_type, opening_balance, opening_balance_type,
        bank_book_opening_date, linked_ledger_id, is_default, is_active
    ) VALUES (
        v_company, 'Test Bank', 'Bengaluru', '1234567890', 'TEST0000001',
        'Current', 0, 'Dr', DATE '2026-04-01', v_bank_ledger, TRUE, TRUE
    )
    RETURNING account_id INTO v_bank;

    INSERT INTO tbl_payment_mode (
        company_id, mode_name, mode_type, linked_ledger_id, is_active, display_order
    ) VALUES (
        v_company, 'Bank Transfer', 'BANK', v_bank_ledger, TRUE, 20
    )
    RETURNING mode_id INTO v_bank_mode;

    INSERT INTO tbl_payment_mode (
        company_id, mode_name, mode_type, linked_ledger_id, is_active, display_order
    ) VALUES
        (v_company, 'UPI', 'UPI', v_cash, TRUE, 30),
        (v_company, 'Cheque', 'CHEQUE', v_cash, TRUE, 40),
        (v_company, 'On Account', 'CREDIT', v_cash, TRUE, 50);

    CALL usp_party_ins(v_customer, v_company, v_user, 'CUSTOMER', 'Test Customer', 'CUST001');
    INSERT INTO tbl_customer_details (
        company_id, customer_id, proprietor_name, billing_address, shipping_address,
        city, pin_code, state_name, state_code, gstin_uin, pan_no,
        mobile_no, email, credit_limit, credit_days
    ) VALUES (
        v_company, v_customer, 'Customer Owner', 'Bengaluru', 'Bengaluru',
        'Bengaluru', '560001', 'Karnataka', '29', '29ABCDE1234F1Z5', 'ABCDE1234F',
        '9888888888', 'customer@example.com', 500000, 30
    );

    CALL usp_party_ins(v_vendor, v_company, v_user, 'VENDOR', 'Test Vendor', 'VEND001');
    INSERT INTO tbl_vendor_details (
        company_id, vendor_id, proprietor_name, address, city, pin_code,
        state_name, state_code, gstin_uin, pan_no, mobile_no, email, credit_days
    ) VALUES (
        v_company, v_vendor, 'Vendor Owner', 'Mysuru', 'Mysuru', '570001',
        'Karnataka', '29', '29PQRSX9876G1Z3', 'PQRSX9876G',
        '9777777777', 'vendor@example.com', 30
    );

    INSERT INTO tbl_item_category (company_id, category_name, is_active)
    VALUES (v_company, 'Feed', TRUE)
    RETURNING category_id INTO v_category;

    INSERT INTO tbl_item_master (
        company_id, item_name, item_description, category_name, item_type, category_id,
        stock_group_id, hsn_sac_code, primary_unit, secondary_unit, conversion_factor,
        alternate_unit, alternate_conversion, tax_rate_id, taxability, opening_quantity,
        opening_rate, purchase_rate, sale_rate, opening_stock, reorder_level, is_active
    ) VALUES (
        v_company, 'Fish Feed 40kg', 'Test fish feed item', 'Feed', 'PRODUCT',
        v_category, v_category, '2309', 'BAG', 'KG', 40.0000,
        'KG', 40.0000, v_tax18, 'TAXABLE', 100.000, 80.00,
        80.00, 100.00, 100.000, 10.000, TRUE
    )
    RETURNING item_id INTO v_item;

    CALL usp_opening_stock_ins(
        v_stock, v_company, v_user, v_item,
        DATE '2026-04-01', 100.000, 80.00
    );

    CALL usp_sale_post(
        v_sale,
        v_company,
        v_user,
        DATE '2026-11-26',
        v_customer,
        jsonb_build_array(
            jsonb_build_object(
                'item_id', v_item,
                'qty_primary', 10,
                'rate', 100,
                'discount_amount', 0,
                'per_unit', 'BAG'
            )
        ),
        'TAX_INVOICE',
        NULL,
        v_bank_mode,
        v_bank,
        NULL,
        NULL,
        NULL,
        NULL,
        NULL,
        NULL,
        'Test seeded intra-state GST sale'
    );

    INSERT INTO acc_ledger (company_id, ledger_name, ledger_code, group_id, is_active)
    SELECT v_company, 'Seed Partner Capital', 'PTR_SEED',
           g.group_id, TRUE
      FROM acc_account_group g
     WHERE g.company_id = v_company AND g.group_name = 'Capital Account'
    RETURNING ledger_id INTO v_partner_ledger;

    INSERT INTO tbl_partner_master (
        company_id, partner_code, partner_name, father_name, address,
        mobile_no, linked_ledger_id, is_active)
    VALUES (
        v_company, fn_get_next_code(v_company, v_fy, 'PTR'),
        'Seed Partner', 'Partner Parent', 'Bengaluru',
        '9666666666', v_partner_ledger, TRUE)
    RETURNING partner_id INTO v_partner;

    CALL usp_partner_investment_post(
        v_investment, v_company, v_user, v_partner,
        DATE '2026-04-02', 100000.00, NULL, v_bank, 'Seed partner investment'
    );

    CALL usp_sale_post(
        v_sample_sale,
        v_company,
        v_user,
        DATE '2026-11-27',
        v_customer,
        jsonb_build_array(
            jsonb_build_object(
                'item_id', v_item,
                'qty_primary', 1,
                'rate', 381356.44,
                'discount_amount', 0,
                'per_unit', 'BAG'
            )
        ),
        'TAX_INVOICE',
        NULL,
        NULL,
        NULL,
        NULL,
        -0.60,
        NULL,
        'CR-NT/0946/26-27',
        DATE '2026-11-27',
        NULL,
        'Seeded sample invoice CR-NT/0946/26-27'
    );
END $$;
