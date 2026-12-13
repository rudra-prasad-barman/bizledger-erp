-- Step 6: trading P&L, cash book and bank book reports.
-- Date: 2026-12-05
-- Rollback note: restore from the Step 1 backup if needed; no destructive rollback is defined.

BEGIN;

UPDATE acc_account_group
   SET affects_gross_profit=TRUE
 WHERE nature='EXPENSE'
   AND group_name IN ('Direct Expenses','Purchase Accounts');
UPDATE acc_account_group
   SET affects_gross_profit=TRUE
 WHERE nature='INCOME'
   AND group_name IN ('Direct Incomes','Direct Income','Sales Accounts');
UPDATE acc_account_group
   SET affects_gross_profit=FALSE
 WHERE nature='EXPENSE'
   AND group_name='Indirect Expenses';
UPDATE acc_account_group
   SET affects_gross_profit=FALSE
 WHERE nature='INCOME'
   AND group_name IN ('Indirect Income','Indirect Incomes');

CREATE OR REPLACE FUNCTION fn_rpt_trading_pl(
    p_company INT,p_bcode TEXT,p_from DATE,p_to DATE)
RETURNS TABLE (
    pl_section TEXT,
    pl_group TEXT,
    pl_ledger TEXT,
    pl_amount NUMERIC)
LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_opening NUMERIC(14,2);
    v_purchases NUMERIC(14,2);
    v_direct_expenses NUMERIC(14,2);
    v_closing NUMERIC(14,2);
    v_sales NUMERIC(14,2);
    v_direct_income NUMERIC(14,2);
    v_cogs NUMERIC(14,2);
    v_gross NUMERIC(14,2);
    v_indirect_expense NUMERIC(14,2);
    v_indirect_income NUMERIC(14,2);
    v_net NUMERIC(14,2);
BEGIN
    IF p_company IS NULL OR p_company<=0 OR p_from IS NULL OR p_to IS NULL OR p_from>p_to THEN
        RAISE EXCEPTION 'A company and valid P&L date range are required';
    END IF;

    SELECT COALESCE(SUM(stock_value),0) INTO v_opening
      FROM fn_stock_valuation(p_company,p_bcode,p_from-1);
    SELECT COALESCE(SUM(
        CASE v.voucher_type
            WHEN 'PURCHASE' THEN v.taxable_amount
            WHEN 'PURCHASE_RETURN' THEN -v.taxable_amount
            ELSE 0 END),0)
      INTO v_purchases
      FROM tbl_voucher_master v
     WHERE v.company_id=p_company
       AND v.voucher_status='POSTED'
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode=p_bcode)
       AND v.voucher_type IN ('PURCHASE','PURCHASE_RETURN');
    SELECT COALESCE(SUM(CASE w.dr_cr WHEN 'Dr' THEN w.amount ELSE -w.amount END),0)
      INTO v_direct_expenses
      FROM wacc_tran w
      JOIN acc_ledger l ON l.ledger_id=w.ledger_id AND l.company_id=w.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
     WHERE w.company_id=p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
       AND g.nature='EXPENSE' AND g.affects_gross_profit
       AND g.group_name NOT IN ('Purchase Accounts');
    SELECT COALESCE(SUM(stock_value),0) INTO v_closing
      FROM fn_stock_valuation(p_company,p_bcode,p_to);
    SELECT COALESCE(SUM(
        CASE v.voucher_type
            WHEN 'SALE' THEN v.taxable_amount
            WHEN 'SALE_RETURN' THEN -v.taxable_amount
            ELSE 0 END),0)
      INTO v_sales
      FROM tbl_voucher_master v
     WHERE v.company_id=p_company
       AND v.voucher_status='POSTED'
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode=p_bcode)
       AND v.voucher_type IN ('SALE','SALE_RETURN');
    SELECT COALESCE(SUM(CASE w.dr_cr WHEN 'Cr' THEN w.amount ELSE -w.amount END),0)
      INTO v_direct_income
      FROM wacc_tran w
      JOIN acc_ledger l ON l.ledger_id=w.ledger_id AND l.company_id=w.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
     WHERE w.company_id=p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
       AND g.nature='INCOME' AND g.affects_gross_profit
       AND g.group_name NOT IN ('Sales Accounts');
    v_cogs:=ROUND(v_opening+v_purchases+v_direct_expenses-v_closing,2);
    v_gross:=ROUND(v_sales+v_direct_income-v_cogs,2);
    SELECT COALESCE(SUM(CASE w.dr_cr WHEN 'Dr' THEN w.amount ELSE -w.amount END),0)
      INTO v_indirect_expense
      FROM wacc_tran w
      JOIN acc_ledger l ON l.ledger_id=w.ledger_id AND l.company_id=w.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
     WHERE w.company_id=p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
       AND g.nature='EXPENSE' AND NOT g.affects_gross_profit;
    SELECT COALESCE(SUM(CASE w.dr_cr WHEN 'Cr' THEN w.amount ELSE -w.amount END),0)
      INTO v_indirect_income
      FROM wacc_tran w
      JOIN acc_ledger l ON l.ledger_id=w.ledger_id AND l.company_id=w.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
     WHERE w.company_id=p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
       AND g.nature='INCOME' AND NOT g.affects_gross_profit;
    v_net:=ROUND(v_gross+v_indirect_income-v_indirect_expense,2);

    RETURN QUERY
    SELECT 'TRADING','Opening Stock','Stock valuation',v_opening
    UNION ALL SELECT 'TRADING','Purchases','Purchases less returns',v_purchases
    UNION ALL SELECT 'TRADING','Direct Expenses','Direct expenses',v_direct_expenses
    UNION ALL SELECT 'TRADING','Closing Stock','Stock valuation',v_closing
    UNION ALL SELECT 'TRADING','COGS','Cost of Goods Sold',v_cogs
    UNION ALL SELECT 'TRADING','Sales','Sales less returns',v_sales
    UNION ALL SELECT 'TRADING','Direct Income','Direct income',v_direct_income
    UNION ALL SELECT 'TRADING','Gross Profit','Gross Profit',v_gross
    UNION ALL SELECT 'TOTAL INCOME','Income','Total income',v_sales+v_direct_income+v_indirect_income
    UNION ALL SELECT 'TOTAL EXPENSE','Expense','Total expense',v_cogs+v_indirect_expense
    UNION ALL
    SELECT 'PROFIT & LOSS','Indirect Expenses',l.ledger_name,
           ROUND(SUM(CASE w.dr_cr WHEN 'Dr' THEN w.amount ELSE -w.amount END),2)
      FROM wacc_tran w
      JOIN acc_ledger l ON l.ledger_id=w.ledger_id AND l.company_id=w.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
     WHERE w.company_id=p_company
       AND w.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
       AND g.nature='EXPENSE' AND NOT g.affects_gross_profit
     GROUP BY l.ledger_name
    UNION ALL SELECT 'PROFIT & LOSS','Indirect Expense','Indirect expenses',v_indirect_expense
    UNION ALL SELECT 'PROFIT & LOSS','Indirect Income','Indirect income',v_indirect_income
    UNION ALL SELECT 'NET PROFIT','Net Profit','Net Profit',v_net
    ORDER BY 1,2,3;
END $$;

DROP FUNCTION IF EXISTS fn_rpt_profit_loss(INT,DATE,DATE,TEXT);
CREATE OR REPLACE FUNCTION fn_rpt_profit_loss(
    p_company INT,p_from DATE,p_to DATE,p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (pl_section TEXT,pl_group TEXT,pl_ledger TEXT,pl_amount NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT * FROM fn_rpt_trading_pl(p_company,p_bcode,p_from,p_to)
$$;

DROP FUNCTION IF EXISTS fn_rpt_cash_book(INT,DATE,DATE,TEXT);
CREATE OR REPLACE FUNCTION fn_rpt_cash_book(
    p_company INT,p_from DATE,p_to DATE,p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    cb_date DATE,cb_voucher_no TEXT,cb_voucher_type TEXT,
    cb_ledger_id INT,cb_ledger_name TEXT,cb_dr NUMERIC,cb_cr NUMERIC,
    cb_balance NUMERIC,cb_narration TEXT,cb_negative BOOLEAN)
LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_opening NUMERIC(14,2):=0;
    v_running NUMERIC(14,2):=0;
BEGIN
    IF p_company IS NULL OR p_company<=0 OR p_from IS NULL OR p_to IS NULL OR p_from>p_to THEN
        RAISE EXCEPTION 'A company and valid cash-book date range are required';
    END IF;
    SELECT COALESCE(SUM(CASE WHEN l.opening_balance_type='Dr' THEN l.opening_balance ELSE -l.opening_balance END),0)
      + COALESCE(SUM(CASE WHEN w.dr_cr='Dr' THEN w.amount ELSE -w.amount END),0)
      INTO v_opening
      FROM acc_ledger l
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
      LEFT JOIN wacc_tran w
        ON w.company_id=l.company_id AND w.ledger_id=l.ledger_id
       AND w.tran_date<p_from
       AND (p_bcode IS NULL OR w.bcode=p_bcode)
     WHERE l.company_id=p_company
       AND g.group_name='Cash-in-Hand'
       AND l.is_active
       AND (p_bcode IS NULL OR l.bcode=p_bcode);
    v_running:=v_opening;
    RETURN QUERY
    SELECT p_from,'OPENING'::TEXT,'OPENING'::TEXT,
           NULL::INT,'Cash in hand'::TEXT,0::NUMERIC,0::NUMERIC,v_opening,'Opening balance'::TEXT,
           (v_opening<0)
    UNION ALL
    SELECT m.tran_date,COALESCE(v.voucher_no::TEXT,m.narration::TEXT,''::TEXT),
           COALESCE(v.voucher_type::TEXT,''::TEXT),
           m.ledger_id,l.ledger_name::TEXT,
           CASE m.dr_cr WHEN 'Dr' THEN m.amount ELSE 0 END,
           CASE m.dr_cr WHEN 'Cr' THEN m.amount ELSE 0 END,
           v_running + SUM(CASE m.dr_cr WHEN 'Dr' THEN m.amount ELSE -m.amount END)
             OVER (ORDER BY m.tran_date,m.tran_id),
           COALESCE(m.narration::TEXT,v.narration::TEXT,''::TEXT),
           (v_running + SUM(CASE m.dr_cr WHEN 'Dr' THEN m.amount ELSE -m.amount END)
             OVER (ORDER BY m.tran_date,m.tran_id))<0
      FROM wacc_tran m
      JOIN acc_ledger l ON l.ledger_id=m.ledger_id AND l.company_id=m.company_id
      JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
      LEFT JOIN tbl_voucher_master v ON v.voucher_id=m.voucher_id AND v.company_id=m.company_id
     WHERE m.company_id=p_company
       AND g.group_name='Cash-in-Hand'
       AND m.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR m.bcode=p_bcode)
     ORDER BY 1,3,2;
END $$;

DROP FUNCTION IF EXISTS fn_rpt_bank_book(INT,INT,DATE,DATE,TEXT);
CREATE OR REPLACE FUNCTION fn_rpt_bank_book(
    p_company INT,p_bank_id INT,p_from DATE,p_to DATE,p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (
    bb_date DATE,bb_voucher_no TEXT,bb_voucher_type TEXT,
    bb_ledger_id INT,bb_ledger_name TEXT,bb_dr NUMERIC,bb_cr NUMERIC,
    bb_balance NUMERIC,bb_narration TEXT,bb_reconciled BOOLEAN)
LANGUAGE plpgsql STABLE AS $$
DECLARE v_ledger INT; v_opening NUMERIC(14,2):=0;
BEGIN
    SELECT linked_ledger_id INTO v_ledger
      FROM acc_company_bank
     WHERE company_id=p_company AND account_id=p_bank_id AND is_active
       AND (p_bcode IS NULL OR bcode=p_bcode);
    IF v_ledger IS NULL THEN
        RAISE EXCEPTION 'Active bank account % not found',p_bank_id;
    END IF;
    SELECT COALESCE(CASE WHEN b.opening_balance_type='Dr'
                         THEN b.opening_balance ELSE -b.opening_balance END,0)
      + COALESCE(SUM(CASE WHEN w.dr_cr='Dr' THEN w.amount ELSE -w.amount END),0)
      INTO v_opening
      FROM acc_company_bank b
      LEFT JOIN wacc_tran w ON w.company_id=b.company_id AND w.ledger_id=b.linked_ledger_id
       AND w.tran_date<p_from AND (p_bcode IS NULL OR w.bcode=p_bcode)
     WHERE b.company_id=p_company AND b.account_id=p_bank_id
     GROUP BY b.opening_balance,b.opening_balance_type;

    RETURN QUERY
    SELECT p_from,'OPENING'::TEXT,'OPENING'::TEXT,v_ledger,l.ledger_name::TEXT,
           0::NUMERIC,0::NUMERIC,v_opening,'Opening balance'::TEXT,FALSE
      FROM acc_ledger l WHERE l.ledger_id=v_ledger
    UNION ALL
    SELECT m.tran_date,COALESCE(v.voucher_no::TEXT,m.narration::TEXT,''::TEXT),
           COALESCE(v.voucher_type::TEXT,''::TEXT),
           m.ledger_id,l.ledger_name::TEXT,
           CASE m.dr_cr WHEN 'Dr' THEN m.amount ELSE 0 END,
           CASE m.dr_cr WHEN 'Cr' THEN m.amount ELSE 0 END,
           v_opening + SUM(CASE m.dr_cr WHEN 'Dr' THEN m.amount ELSE -m.amount END)
             OVER (ORDER BY m.tran_date,m.tran_id),
           COALESCE(m.narration::TEXT,v.narration::TEXT,''::TEXT),
           EXISTS (
               SELECT 1 FROM tbl_bank_reconciliation r
                WHERE r.company_id=p_company
                  AND r.matched_tran_id=m.tran_id)
      FROM wacc_tran m
      JOIN acc_ledger l ON l.ledger_id=m.ledger_id AND l.company_id=m.company_id
      LEFT JOIN tbl_voucher_master v ON v.voucher_id=m.voucher_id AND v.company_id=m.company_id
     WHERE m.company_id=p_company AND m.ledger_id=v_ledger
       AND m.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR m.bcode=p_bcode)
     ORDER BY 1,3,2;
END $$;

COMMIT;
