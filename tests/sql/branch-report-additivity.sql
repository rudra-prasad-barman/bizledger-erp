BEGIN;

DO $test$
DECLARE
    v_company INT;
    v_user INT;
    v_customer INT;
    v_vendor INT;
    v_partner INT;
    v_item INT;
    v_cash_mode INT;
    v_sales_ledger INT;
    v_department INT;
    v_employee INT;
    v_slip BIGINT;
    v_investment_id BIGINT;
    v_branch_a TEXT;
    v_branch_b TEXT;
    v_entry_id BIGINT;
    v_voucher_id BIGINT;
    v_error TEXT;
    v_a RECORD;
    v_b RECORD;
    v_all RECORD;
    v_party_a NUMERIC;
    v_party_b NUMERIC;
    v_party_all NUMERIC;
    v_hsn_item_quantity NUMERIC;
    v_hsn_expected_quantity NUMERIC;
    v_cash_final NUMERIC;
    v_cash_expected NUMERIC;
BEGIN
    SELECT company_id INTO v_company
      FROM tbl_company_profile ORDER BY company_id LIMIT 1;
    SELECT user_id INTO v_user
      FROM tbl_user_master
     WHERE company_id = v_company
       AND upper(user_role) = 'ADMIN'
       AND is_active AND NOT islock
     ORDER BY user_id LIMIT 1;
    SELECT customer_id INTO v_customer
      FROM tbl_customer_master
     WHERE company_id = v_company ORDER BY customer_id LIMIT 1;
    SELECT vendor_id INTO v_vendor
      FROM tbl_vendor_master
     WHERE company_id = v_company ORDER BY vendor_id LIMIT 1;
    SELECT partner_id INTO v_partner
      FROM tbl_partner_master
     WHERE company_id = v_company AND is_active ORDER BY partner_id LIMIT 1;
    SELECT item_id INTO v_item
      FROM tbl_item_master
     WHERE company_id = v_company AND is_active
     ORDER BY item_id LIMIT 1;
    SELECT mode_id INTO v_cash_mode
      FROM tbl_payment_mode
     WHERE company_id = v_company AND mode_name = 'Cash' AND is_active
     ORDER BY mode_id LIMIT 1;
    SELECT bcode INTO v_branch_a
      FROM tbl_branch_master
     WHERE company_id = v_company AND is_active
     ORDER BY branch_id LIMIT 1;
    SELECT ledger_id INTO v_sales_ledger
      FROM acc_ledger
     WHERE company_id = v_company AND ledger_code = 'SYS_SALES'
     ORDER BY ledger_id LIMIT 1;

    IF v_company IS NULL OR v_user IS NULL OR v_customer IS NULL
       OR v_vendor IS NULL OR v_partner IS NULL OR v_item IS NULL OR v_cash_mode IS NULL
       OR v_branch_a IS NULL OR v_sales_ledger IS NULL THEN
        RAISE EXCEPTION 'Fresh-install seed data is missing branch test prerequisites';
    END IF;
    IF (SELECT count(*) FROM tbl_branch_master WHERE company_id = v_company AND is_active) <> 1 THEN
        RAISE EXCEPTION 'Run this test on a fresh seeded database with one active branch';
    END IF;

    INSERT INTO tbl_branch_master(company_id, branch_name, is_active)
    VALUES (v_company, 'Branch report test', TRUE)
    RETURNING bcode INTO v_branch_b;

    BEGIN
        CALL usp_sale_post(
            v_voucher_id, v_company, v_user, DATE '2026-11-27', v_customer,
            jsonb_build_array(jsonb_build_object(
                'item_id', v_item, 'qty_primary', 1, 'rate', 100,
                'discount_amount', 0, 'per_unit', 'BAG')),
            'TAX_INVOICE', NULL, NULL, NULL, NULL, NULL, NULL, NULL,
            NULL, NULL, 'Expected branch stock rejection', NULL, NULL, v_branch_b);
        RAISE EXCEPTION 'Sale incorrectly used stock from another branch';
    EXCEPTION WHEN OTHERS THEN
        GET STACKED DIAGNOSTICS v_error = MESSAGE_TEXT;
        IF v_error NOT LIKE 'Only 0% available' THEN
            RAISE;
        END IF;
    END;

    CALL usp_stock_entry_post(
        v_entry_id, v_company, v_user, DATE '2026-11-27', 'IN',
        'Branch report test', 'Scratch-only test stock',
        jsonb_build_array(jsonb_build_object(
            'item_id', v_item, 'qty', 10, 'rate', 80)),
        v_branch_b);

    CALL usp_sale_post(
        v_voucher_id, v_company, v_user, DATE '2026-11-27', v_customer,
        jsonb_build_array(jsonb_build_object(
            'item_id', v_item, 'qty_primary', 1, 'rate', 100,
            'discount_amount', 0, 'per_unit', 'BAG')),
        'TAX_INVOICE', NULL, NULL, NULL, NULL, NULL, NULL, NULL,
        NULL, NULL, 'Branch B credit sale', NULL, NULL, v_branch_b);

    CALL usp_sale_post(
        v_voucher_id, v_company, v_user, DATE '2026-11-27', v_customer,
        jsonb_build_array(jsonb_build_object(
            'item_id', v_item, 'qty_primary', 1, 'rate', 100,
            'discount_amount', 0, 'per_unit', 'BAG')),
        'TAX_INVOICE', NULL, v_cash_mode, NULL, NULL, NULL, NULL, NULL,
        NULL, NULL, 'Branch B cash sale',
        jsonb_build_array(jsonb_build_object(
            'payment_mode_id', v_cash_mode, 'bank_account_id', NULL,
            'amount', 118, 'reference_no', 'branch-report-test')),
        NULL, v_branch_b);

    CALL usp_purchase_post(
        v_voucher_id, v_company, v_user, DATE '2026-11-27', v_vendor,
        jsonb_build_array(jsonb_build_object(
            'item_id', v_item, 'qty_primary', 1, 'rate', 80,
            'discount_amount', 0, 'per_unit', 'BAG')),
        'TAX_INVOICE', NULL, NULL, NULL, NULL, NULL, NULL, NULL,
        NULL, NULL, 'Branch B purchase', NULL, NULL, v_branch_b);

    CALL usp_partner_investment_post(
        v_investment_id, v_company, v_user, v_partner, DATE '2026-11-27',
        500, v_cash_mode, NULL, 'Branch B investment', v_branch_b);

    CALL usp_receipt_post(
        v_voucher_id, v_company, v_user, DATE '2026-11-27', v_customer,
        59, NULL, v_cash_mode, 'branch-report-test', NULL,
        'Branch B partial receipt', NULL, v_branch_b);

    INSERT INTO tbl_department_master(company_id, department_name, is_active)
    VALUES (v_company, 'Branch report test', TRUE)
    RETURNING department_id INTO v_department;
    INSERT INTO tbl_employee_master(
        company_id, employee_code, full_name, joining_date, department_id, branch_id, is_active)
    VALUES (
        v_company, 'BRANCH-REPORT-TEST', 'Branch Report Test', DATE '2026-04-01',
        v_department,
        (SELECT branch_id FROM tbl_branch_master
          WHERE company_id = v_company AND bcode = v_branch_b),
        TRUE)
    RETURNING employee_id INTO v_employee;
    INSERT INTO tbl_employee_salary(
        company_id, bcode, employee_id, effective_from, basic_salary,
        hra, allowance, deduction, gross_salary, created_by)
    VALUES (v_company, v_branch_b, v_employee, DATE '2026-04-01',
            9000, 1000, 0, 1000, 10000, v_user);
    INSERT INTO tbl_attendance_daily(
        company_id, bcode, employee_id, att_date, status, worked_minutes, created_by)
    VALUES (v_company, v_branch_b, v_employee, DATE '2026-11-01',
            'PRESENT', 480, v_user);
    CALL usp_salary_generate(v_company, v_user, DATE '2026-11-01', v_branch_b);
    SELECT slip_id INTO v_slip
      FROM tbl_salary_slip
     WHERE company_id = v_company AND employee_id = v_employee
       AND period_month = DATE '2026-11-01' AND bcode = v_branch_b;
    IF v_slip IS NULL THEN
        RAISE EXCEPTION 'Salary generation did not create a Branch B slip';
    END IF;
    CALL usp_salary_payment_post(
        v_voucher_id, v_company, v_user, v_slip, DATE '2026-11-27',
        v_cash_mode, NULL, v_branch_b);
    IF NOT EXISTS (
        SELECT 1 FROM tbl_salary_payment
         WHERE company_id = v_company AND slip_id = v_slip AND bcode = v_branch_b
    ) THEN
        RAISE EXCEPTION 'Salary payment did not retain the Branch B code';
    END IF;

    SELECT COALESCE(sum(sales), 0) AS sales,
           COALESCE(sum(purchases), 0) AS purchases
      INTO v_a
      FROM fn_dash_sales_purchase(v_company, DATE '2026-04-01', DATE '2027-03-31', 'MONTH', v_branch_a);
    SELECT COALESCE(sum(sales), 0) AS sales,
           COALESCE(sum(purchases), 0) AS purchases
      INTO v_b
      FROM fn_dash_sales_purchase(v_company, DATE '2026-04-01', DATE '2027-03-31', 'MONTH', v_branch_b);
    SELECT COALESCE(sum(sales), 0) AS sales,
           COALESCE(sum(purchases), 0) AS purchases
      INTO v_all
      FROM fn_dash_sales_purchase(v_company, DATE '2026-04-01', DATE '2027-03-31', 'MONTH', NULL);
    IF v_all.sales <> v_a.sales + v_b.sales
       OR v_all.purchases <> v_a.purchases + v_b.purchases THEN
        RAISE EXCEPTION 'Dashboard sales/purchases do not add across branches';
    END IF;

    SELECT * INTO v_a
      FROM fn_dash_kpis(v_company, DATE '2026-04-01', DATE '2027-03-31', DATE '2027-03-31', v_branch_a);
    SELECT * INTO v_b
      FROM fn_dash_kpis(v_company, DATE '2026-04-01', DATE '2027-03-31', DATE '2027-03-31', v_branch_b);
    SELECT * INTO v_all
      FROM fn_dash_kpis(v_company, DATE '2026-04-01', DATE '2027-03-31', DATE '2027-03-31', NULL);
    IF v_all.sales <> v_a.sales + v_b.sales
       OR v_all.purchases <> v_a.purchases + v_b.purchases
       OR v_all.income <> v_a.income + v_b.income
       OR v_all.expenses <> v_a.expenses + v_b.expenses
       OR v_all.net_profit <> v_a.net_profit + v_b.net_profit
       OR v_all.cash_bank <> v_a.cash_bank + v_b.cash_bank
       OR v_all.receivables <> v_a.receivables + v_b.receivables
       OR v_all.payables <> v_a.payables + v_b.payables THEN
        RAISE EXCEPTION 'Dashboard KPIs do not add across branches: all %, branch A %, branch B %',
            to_jsonb(v_all), to_jsonb(v_a), to_jsonb(v_b);
    END IF;
    IF v_b.sales = 0 OR v_b.purchases = 0 OR v_b.receivables = 0 OR v_b.cash_bank = 0 THEN
        RAISE EXCEPTION 'Branch B dashboard sample transactions were not included';
    END IF;

    SELECT COALESCE(sum(CASE WHEN dr_cr = 'Dr' THEN balance ELSE -balance END), 0) AS balance
      INTO v_a
      FROM fn_dash_bank_balances(v_company, DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(CASE WHEN dr_cr = 'Dr' THEN balance ELSE -balance END), 0) AS balance
      INTO v_b
      FROM fn_dash_bank_balances(v_company, DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(CASE WHEN dr_cr = 'Dr' THEN balance ELSE -balance END), 0) AS balance
      INTO v_all
      FROM fn_dash_bank_balances(v_company, DATE '2027-03-31', NULL);
    IF v_all.balance <> v_a.balance + v_b.balance THEN
        RAISE EXCEPTION 'Dashboard bank balances do not add across branches';
    END IF;

    SELECT COALESCE(sum(ie_amount), 0) AS amount
      INTO v_a
      FROM fn_rpt_income_expense(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 NULL, NULL, v_branch_a);
    SELECT COALESCE(sum(ie_amount), 0) AS amount
      INTO v_b
      FROM fn_rpt_income_expense(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 NULL, NULL, v_branch_b);
    SELECT COALESCE(sum(ie_amount), 0) AS amount
      INTO v_all
      FROM fn_rpt_income_expense(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 NULL, NULL, NULL);
    IF v_all.amount <> v_a.amount + v_b.amount THEN
        RAISE EXCEPTION 'Income and Expense does not add across branches';
    END IF;

    SELECT COALESCE(sum(ps_income), 0) AS income,
           COALESCE(sum(ps_expense), 0) AS expense,
           COALESCE(sum(ps_net), 0) AS net
      INTO v_a
      FROM fn_rpt_period_summary(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 'MONTH', v_branch_a);
    SELECT COALESCE(sum(ps_income), 0) AS income,
           COALESCE(sum(ps_expense), 0) AS expense,
           COALESCE(sum(ps_net), 0) AS net
      INTO v_b
      FROM fn_rpt_period_summary(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 'MONTH', v_branch_b);
    SELECT COALESCE(sum(ps_income), 0) AS income,
           COALESCE(sum(ps_expense), 0) AS expense,
           COALESCE(sum(ps_net), 0) AS net
      INTO v_all
      FROM fn_rpt_period_summary(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                 'MONTH', NULL);
    IF v_all.income <> v_a.income + v_b.income
       OR v_all.expense <> v_a.expense + v_b.expense
       OR v_all.net <> v_a.net + v_b.net THEN
        RAISE EXCEPTION 'Period Summary does not add across branches';
    END IF;

    SELECT COALESCE(sum(gst_invoice_count), 0) AS invoices,
           COALESCE(sum(gst_taxable), 0) AS taxable,
           COALESCE(sum(gst_total_tax), 0) AS tax
      INTO v_a
      FROM fn_rpt_gst_summary(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(gst_invoice_count), 0) AS invoices,
           COALESCE(sum(gst_taxable), 0) AS taxable,
           COALESCE(sum(gst_total_tax), 0) AS tax
      INTO v_b
      FROM fn_rpt_gst_summary(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(gst_invoice_count), 0) AS invoices,
           COALESCE(sum(gst_taxable), 0) AS taxable,
           COALESCE(sum(gst_total_tax), 0) AS tax
      INTO v_all
      FROM fn_rpt_gst_summary(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.invoices <> v_a.invoices + v_b.invoices
       OR v_all.taxable <> v_a.taxable + v_b.taxable
       OR v_all.tax <> v_a.tax + v_b.tax THEN
        RAISE EXCEPTION 'GST Summary does not add across branches';
    END IF;

    SELECT COALESCE(sum(hsn_qty), 0) AS quantity,
           COALESCE(sum(hsn_taxable), 0) AS taxable,
           COALESCE(sum(hsn_total_tax), 0) AS tax
      INTO v_a
      FROM fn_rpt_gst_hsn(v_company, 'SALE', DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(hsn_qty), 0) AS quantity,
           COALESCE(sum(hsn_taxable), 0) AS taxable,
           COALESCE(sum(hsn_total_tax), 0) AS tax
      INTO v_b
      FROM fn_rpt_gst_hsn(v_company, 'SALE', DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(hsn_qty), 0) AS quantity,
           COALESCE(sum(hsn_taxable), 0) AS taxable,
           COALESCE(sum(hsn_total_tax), 0) AS tax
      INTO v_all
      FROM fn_rpt_gst_hsn(v_company, 'SALE', DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.quantity <> v_a.quantity + v_b.quantity
       OR v_all.taxable <> v_a.taxable + v_b.taxable
       OR v_all.tax <> v_a.tax + v_b.tax THEN
        RAISE EXCEPTION 'HSN Report does not add across branches';
    END IF;
    SELECT hsn_qty INTO v_hsn_item_quantity
      FROM fn_rpt_gst_hsn(
          v_company, 'SALE', DATE '2026-04-01', DATE '2027-03-31', v_branch_b)
     WHERE hsn_description = (
         SELECT item_name FROM tbl_item_master
          WHERE company_id = v_company AND item_id = v_item);
    SELECT COALESCE(SUM(
               (CASE WHEN v.voucher_type = 'SALE_RETURN'
                     THEN -d.qty_primary ELSE d.qty_primary END)
               / COALESCE(NULLIF(pack.base_qty, 0), 1)), 0)
      INTO v_hsn_expected_quantity
      FROM tbl_voucher_item_details d
      JOIN tbl_voucher_master v ON v.voucher_id = d.voucher_id
      JOIN tbl_item_master i ON i.company_id = d.company_id AND i.item_id = d.item_id
      LEFT JOIN tbl_item_unit_pack pack
        ON pack.company_id = i.company_id
       AND pack.item_id = i.item_id
       AND pack.unit_id = i.primary_unit_id
     WHERE v.company_id = v_company
       AND v.bcode = v_branch_b
       AND v.voucher_status = 'POSTED'
       AND v.voucher_type IN ('SALE', 'SALE_RETURN')
       AND v.voucher_date BETWEEN DATE '2026-04-01' AND DATE '2027-03-31'
       AND d.item_id = v_item;
    IF v_hsn_item_quantity IS DISTINCT FROM v_hsn_expected_quantity THEN
        RAISE EXCEPTION
            'HSN quantity % does not match the primary-unit quantity %',
            v_hsn_item_quantity, v_hsn_expected_quantity;
    END IF;

    SELECT count(*) AS invoices, COALESCE(sum(b2b_invoice_value), 0) AS value
      INTO v_a
      FROM fn_rpt_gstr1_b2b(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT count(*) AS invoices, COALESCE(sum(b2b_invoice_value), 0) AS value
      INTO v_b
      FROM fn_rpt_gstr1_b2b(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT count(*) AS invoices, COALESCE(sum(b2b_invoice_value), 0) AS value
      INTO v_all
      FROM fn_rpt_gstr1_b2b(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.invoices <> v_a.invoices + v_b.invoices
       OR v_all.value <> v_a.value + v_b.value THEN
        RAISE EXCEPTION 'GSTR-1 B2B does not add across branches';
    END IF;

    SELECT COALESCE(sum(tb_period_dr), 0) AS period_dr,
           COALESCE(sum(tb_period_cr), 0) AS period_cr,
           COALESCE(sum(tb_close_dr), 0) AS close_dr,
           COALESCE(sum(tb_close_cr), 0) AS close_cr
      INTO v_a
      FROM fn_rpt_trial_balance(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(tb_period_dr), 0) AS period_dr,
           COALESCE(sum(tb_period_cr), 0) AS period_cr,
           COALESCE(sum(tb_close_dr), 0) AS close_dr,
           COALESCE(sum(tb_close_cr), 0) AS close_cr
      INTO v_b
      FROM fn_rpt_trial_balance(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(tb_period_dr), 0) AS period_dr,
           COALESCE(sum(tb_period_cr), 0) AS period_cr,
           COALESCE(sum(tb_close_dr), 0) AS close_dr,
           COALESCE(sum(tb_close_cr), 0) AS close_cr
      INTO v_all
      FROM fn_rpt_trial_balance(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.period_dr <> v_a.period_dr + v_b.period_dr
       OR v_all.period_cr <> v_a.period_cr + v_b.period_cr
       OR v_all.close_dr <> v_a.close_dr + v_b.close_dr
       OR v_all.close_cr <> v_a.close_cr + v_b.close_cr THEN
        RAISE EXCEPTION
            'Trial Balance totals differ: period Dr all % vs branches %, period Cr all % vs branches %, close Dr all % vs branches %, close Cr all % vs branches %',
            v_all.period_dr, v_a.period_dr + v_b.period_dr,
            v_all.period_cr, v_a.period_cr + v_b.period_cr,
            v_all.close_dr, v_a.close_dr + v_b.close_dr,
            v_all.close_cr, v_a.close_cr + v_b.close_cr;
    END IF;

    SELECT COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL INCOME'), 0) AS income,
           COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL EXPENSE'), 0) AS expenses
      INTO v_a
      FROM fn_rpt_profit_loss(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL INCOME'), 0) AS income,
           COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL EXPENSE'), 0) AS expenses
      INTO v_b
      FROM fn_rpt_profit_loss(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL INCOME'), 0) AS income,
           COALESCE(sum(pl_amount) FILTER (WHERE pl_section = 'TOTAL EXPENSE'), 0) AS expenses
      INTO v_all
      FROM fn_rpt_profit_loss(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.income <> v_a.income + v_b.income
       OR v_all.expenses <> v_a.expenses + v_b.expenses THEN
        RAISE EXCEPTION 'Profit and Loss does not add across branches';
    END IF;

    SELECT COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL ASSETS'), 0) AS assets,
           COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL LIABILITIES'), 0) AS liabilities
      INTO v_a
      FROM fn_rpt_balance_sheet(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL ASSETS'), 0) AS assets,
           COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL LIABILITIES'), 0) AS liabilities
      INTO v_b
      FROM fn_rpt_balance_sheet(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL ASSETS'), 0) AS assets,
           COALESCE(sum(bs_amount) FILTER (WHERE bs_side = 'TOTAL LIABILITIES'), 0) AS liabilities
      INTO v_all
      FROM fn_rpt_balance_sheet(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.assets <> v_a.assets + v_b.assets
       OR v_all.liabilities <> v_a.liabilities + v_b.liabilities THEN
        RAISE EXCEPTION 'Balance Sheet does not add across branches';
    END IF;

    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_a
      FROM fn_rpt_party_balance(v_company, 'CUSTOMER', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_b
      FROM fn_rpt_party_balance(v_company, 'CUSTOMER', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_all
      FROM fn_rpt_party_balance(v_company, 'CUSTOMER', DATE '2027-03-31', NULL);
    IF v_party_all <> v_party_a + v_party_b THEN
        RAISE EXCEPTION 'Customer balances do not add across branches';
    END IF;

    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_a
      FROM fn_rpt_party_balance(v_company, 'VENDOR', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_b
      FROM fn_rpt_party_balance(v_company, 'VENDOR', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(CASE WHEN po_dr_cr = 'Dr' THEN po_balance ELSE -po_balance END), 0)
      INTO v_party_all
      FROM fn_rpt_party_balance(v_company, 'VENDOR', DATE '2027-03-31', NULL);
    IF v_party_all <> v_party_a + v_party_b OR v_party_b = 0 THEN
        RAISE EXCEPTION 'Vendor balances do not add across branches';
    END IF;

    SELECT COALESCE(sum(ra_bill_amount), 0) AS bills,
           COALESCE(sum(ra_unpaid), 0) AS unpaid
      INTO v_a
      FROM fn_rpt_receivable_aging(v_company, DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(ra_bill_amount), 0) AS bills,
           COALESCE(sum(ra_unpaid), 0) AS unpaid
      INTO v_b
      FROM fn_rpt_receivable_aging(v_company, DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(ra_bill_amount), 0) AS bills,
           COALESCE(sum(ra_unpaid), 0) AS unpaid
      INTO v_all
      FROM fn_rpt_receivable_aging(v_company, DATE '2027-03-31', NULL);
    IF v_b.bills <> 118 OR v_b.unpaid <> 59 THEN
        RAISE EXCEPTION
            'Branch B aging should retain only the unpaid portion of its credit bill: bill %, unpaid %',
            v_b.bills, v_b.unpaid;
    END IF;
    IF v_all.bills <> v_a.bills + v_b.bills
       OR v_all.unpaid <> v_a.unpaid + v_b.unpaid THEN
        RAISE EXCEPTION 'Receivable aging does not add across branches';
    END IF;

    SELECT COALESCE(sum(cb_dr), 0) AS debit, COALESCE(sum(cb_cr), 0) AS credit
      INTO v_a
      FROM fn_rpt_cash_book(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(cb_dr), 0) AS debit, COALESCE(sum(cb_cr), 0) AS credit
      INTO v_b
      FROM fn_rpt_cash_book(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(cb_dr), 0) AS debit, COALESCE(sum(cb_cr), 0) AS credit
      INTO v_all
      FROM fn_rpt_cash_book(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.debit <> v_a.debit + v_b.debit
       OR v_all.credit <> v_a.credit + v_b.credit THEN
        RAISE EXCEPTION 'Cash Book does not add across branches';
    END IF;
    IF v_b.debit = 0 THEN
        RAISE EXCEPTION 'Branch B cash transaction is missing from Cash Book';
    END IF;
    SELECT cb_balance INTO v_cash_final
      FROM fn_rpt_cash_book(
          v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b)
          WITH ORDINALITY AS cash_rows
     ORDER BY ordinality DESC
     LIMIT 1;
    SELECT opening.cb_balance + COALESCE(movements.net, 0)
      INTO v_cash_expected
      FROM fn_rpt_cash_book(
          v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b) opening
      CROSS JOIN LATERAL (
          SELECT sum(cb_dr - cb_cr) AS net
            FROM fn_rpt_cash_book(
                v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b)
           WHERE cb_voucher_type <> 'OPENING'
      ) movements
     WHERE opening.cb_voucher_type = 'OPENING';
    IF v_cash_final <> v_cash_expected THEN
        RAISE EXCEPTION
            'Cash Book final running balance % does not match opening plus movements %',
            v_cash_final, v_cash_expected;
    END IF;

    SELECT COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Dr'), 0) AS debit,
           COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Cr'), 0) AS credit
      INTO v_a
      FROM fn_rpt_day_book(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Dr'), 0) AS debit,
           COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Cr'), 0) AS credit
      INTO v_b
      FROM fn_rpt_day_book(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Dr'), 0) AS debit,
           COALESCE(sum(db_amount) FILTER (WHERE db_dr_cr = 'Cr'), 0) AS credit
      INTO v_all
      FROM fn_rpt_day_book(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.debit <> v_a.debit + v_b.debit
       OR v_all.credit <> v_a.credit + v_b.credit THEN
        RAISE EXCEPTION 'Day Book does not add across branches';
    END IF;

    SELECT COALESCE(sum(sr_in), 0) AS stock_in,
           COALESCE(sum(sr_out), 0) AS stock_out
      INTO v_a
      FROM fn_rpt_stock_register(v_company, v_item, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(sr_in), 0) AS stock_in,
           COALESCE(sum(sr_out), 0) AS stock_out
      INTO v_b
      FROM fn_rpt_stock_register(v_company, v_item, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(sr_in), 0) AS stock_in,
           COALESCE(sum(sr_out), 0) AS stock_out
      INTO v_all
      FROM fn_rpt_stock_register(v_company, v_item, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.stock_in <> v_a.stock_in + v_b.stock_in
       OR v_all.stock_out <> v_a.stock_out + v_b.stock_out
       OR v_b.stock_in = 0 THEN
        RAISE EXCEPTION 'Stock Register does not add across branches';
    END IF;

    SELECT COALESCE(sum(is_closing_qty), 0) AS quantity,
           COALESCE(sum(is_valuation), 0) AS valuation
      INTO v_a
      FROM fn_rpt_stock_summary(v_company, DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(is_closing_qty), 0) AS quantity,
           COALESCE(sum(is_valuation), 0) AS valuation
      INTO v_b
      FROM fn_rpt_stock_summary(v_company, DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(is_closing_qty), 0) AS quantity,
           COALESCE(sum(is_valuation), 0) AS valuation
      INTO v_all
      FROM fn_rpt_stock_summary(v_company, DATE '2027-03-31', NULL);
    IF v_all.quantity <> v_a.quantity + v_b.quantity
       OR v_all.valuation <> v_a.valuation + v_b.valuation
       OR v_b.quantity <= 0 THEN
        RAISE EXCEPTION 'Stock Availability does not add across branches';
    END IF;

    SELECT COALESCE(sum(stock_value), 0) AS valuation
      INTO v_a
      FROM fn_stock_valuation(v_company, v_branch_a, DATE '2027-03-31');
    SELECT COALESCE(sum(stock_value), 0) AS valuation
      INTO v_b
      FROM fn_stock_valuation(v_company, v_branch_b, DATE '2027-03-31');
    SELECT COALESCE(sum(stock_value), 0) AS valuation
      INTO v_all
      FROM fn_stock_valuation(v_company, NULL, DATE '2027-03-31');
    IF v_all.valuation <> v_a.valuation + v_b.valuation THEN
        RAISE EXCEPTION 'Weighted-average stock valuation does not add across branches';
    END IF;

    SELECT COALESCE(sum(sr_transaction_amount), 0) AS total
      INTO v_a
      FROM fn_rpt_sale_register(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL, v_branch_a);
    SELECT COALESCE(sum(sr_transaction_amount), 0) AS total
      INTO v_b
      FROM fn_rpt_sale_register(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL, v_branch_b);
    SELECT COALESCE(sum(sr_transaction_amount), 0) AS total
      INTO v_all
      FROM fn_rpt_sale_register(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL, NULL);
    IF v_all.total <> v_a.total + v_b.total THEN
        RAISE EXCEPTION 'Sale Register does not add across branches';
    END IF;

    SELECT COALESCE(sum(sd_total_amount), 0) AS total
      INTO v_a
      FROM fn_rpt_sales_daily(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(sd_total_amount), 0) AS total
      INTO v_b
      FROM fn_rpt_sales_daily(v_company, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(sd_total_amount), 0) AS total
      INTO v_all
      FROM fn_rpt_sales_daily(v_company, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.total <> v_a.total + v_b.total THEN
        RAISE EXCEPTION 'Daily Sale Report does not add across branches';
    END IF;

    SELECT COALESCE(sum(pi_amount), 0) AS amount
      INTO v_a
      FROM fn_rpt_partner_investment(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                     NULL, v_branch_a);
    SELECT COALESCE(sum(pi_amount), 0) AS amount
      INTO v_b
      FROM fn_rpt_partner_investment(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                     NULL, v_branch_b);
    SELECT COALESCE(sum(pi_amount), 0) AS amount
      INTO v_all
      FROM fn_rpt_partner_investment(v_company, DATE '2026-04-01', DATE '2027-03-31',
                                     NULL, NULL);
    IF v_all.amount <> v_a.amount + v_b.amount OR v_b.amount <> 500 THEN
        RAISE EXCEPTION 'Partner Investment report does not include Branch B correctly';
    END IF;

    SELECT COALESCE(sum(stmt_debit), 0) AS debit,
           COALESCE(sum(stmt_credit), 0) AS credit
      INTO v_a
      FROM fn_rpt_ledger(v_company, v_sales_ledger, DATE '2026-04-01', DATE '2027-03-31', v_branch_a);
    SELECT COALESCE(sum(stmt_debit), 0) AS debit,
           COALESCE(sum(stmt_credit), 0) AS credit
      INTO v_b
      FROM fn_rpt_ledger(v_company, v_sales_ledger, DATE '2026-04-01', DATE '2027-03-31', v_branch_b);
    SELECT COALESCE(sum(stmt_debit), 0) AS debit,
           COALESCE(sum(stmt_credit), 0) AS credit
      INTO v_all
      FROM fn_rpt_ledger(v_company, v_sales_ledger, DATE '2026-04-01', DATE '2027-03-31', NULL);
    IF v_all.debit <> v_a.debit + v_b.debit
       OR v_all.credit <> v_a.credit + v_b.credit THEN
        RAISE EXCEPTION 'Ledger report does not add across branches';
    END IF;
END
$test$;

ROLLBACK;
