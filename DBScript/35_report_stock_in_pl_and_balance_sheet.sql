-- =====================================================================
-- 35_report_stock_in_pl_and_balance_sheet.sql
-- Purpose : Two report corrections found by the QA run of 2026-12-06.
--           1) Profit & Loss (fn_rpt_trading_pl)
--              Opening stock was only "stock value on the day before From". An OPENING stock entry
--              dated inside the period (normally: on the first day of the financial year) was counted
--              in neither opening stock nor purchases, but it WAS counted in closing stock - so it
--              showed as profit. QA: FY P&L had COGS -6,320 and profit overstated by the 8,000
--              opening stock. Opening stock now also includes OPENING-type stock rows dated inside
--              the period. Nothing else in the P&L changes.
--           2) Balance Sheet (fn_rpt_balance_sheet, the 4-argument version the report page uses)
--              Built only from ledgers, it had no stock in hand: closing stock was missing from the
--              assets and its "Profit for period" did not match the Profit & Loss report (it was the
--              P&L profit minus closing stock plus opening stock). Now, per branch:
--                ASSETS      Stock-in-Hand / Closing stock          = stock valuation on the as-on date
--                LIABILITIES Profit for period                      = ledger profit + closing - opening stock
--                                                                     (same figure as Profit & Loss)
--                LIABILITIES Opening Stock / Opening stock value    = stock value at FY start (+ OPENING
--                                                                     entries in the year) - stock that came
--                                                                     in without any ledger entry
--              Totals still balance: the new asset equals the two new liability amounts.
--              The 3-argument overload (not used by the app) is left unchanged.
-- Safe    : CREATE OR REPLACE FUNCTION only (same signatures and result columns). No DELETE / DROP /
--           TRUNCATE. No data is changed. Re-runnable.
-- Run     : psql, after 34.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 35_report_stock_in_pl_and_balance_sheet.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 35_report_stock_in_pl_and_balance_sheet.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: re-run fn_rpt_trading_pl from 17_step6_profit_cash_bank_reports.sql and
--           fn_rpt_balance_sheet from the branch-report script that defined it.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

-- 1) P&L: patch the opening-stock statement in place (the rest of the function is kept as it is).
DO $$
DECLARE
    v_def TEXT;
    v_old CONSTANT TEXT :=
'    SELECT COALESCE(SUM(stock_value),0) INTO v_opening
      FROM fn_stock_valuation(p_company,p_bcode,p_from-1);';
    v_new CONSTANT TEXT :=
'    SELECT COALESCE(SUM(stock_value),0) INTO v_opening
      FROM fn_stock_valuation(p_company,p_bcode,p_from-1);
    -- Script 35: OPENING stock entries dated inside the period belong to opening stock.
    SELECT v_opening + COALESCE(SUM(SIGN(s.qty)
             * COALESCE(s.cost_value, ROUND(ABS(s.qty)*COALESCE(s.cost_rate,s.rate,0),2))),0)
      INTO v_opening
      FROM tbl_stock_tran s
     WHERE s.company_id=p_company
       AND s.tran_type=''OPENING''
       AND s.tran_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR s.bcode=p_bcode);';
BEGIN
    -- Script 17 was saved with CRLF line ends; compare without CR.
    v_def := replace(pg_get_functiondef('fn_rpt_trading_pl(integer,text,date,date)'::regprocedure), chr(13), '');
    IF position('Script 35: OPENING stock entries' IN v_def) > 0 THEN
        RAISE NOTICE 'fn_rpt_trading_pl: already patched - skipped';
    ELSIF position(v_old IN v_def) = 0 THEN
        RAISE EXCEPTION 'fn_rpt_trading_pl: opening-stock statement not found - function differs from script 17, not patched';
    ELSE
        EXECUTE replace(v_def, v_old, v_new);
        RAISE NOTICE 'fn_rpt_trading_pl: opening stock now includes OPENING entries inside the period';
    END IF;
END
$$;

-- 2) Balance Sheet with stock in hand.
CREATE OR REPLACE FUNCTION public.fn_rpt_balance_sheet(p_company integer, p_fy_start date, p_as_on date, p_bcode text DEFAULT NULL::text)
 RETURNS TABLE(bs_side text, bs_group text, bs_ledger text, bs_amount numeric)
 LANGUAGE sql
 STABLE
AS $function$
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
    stock AS (
        SELECT branch.bcode, branch.branch_name,
               (SELECT COALESCE(SUM(v.stock_value), 0)
                  FROM fn_stock_valuation(p_company, branch.bcode, p_as_on) v) AS closing,
               (SELECT COALESCE(SUM(v.stock_value), 0)
                  FROM fn_stock_valuation(p_company, branch.bcode, p_fy_start - 1) v)
             + (SELECT COALESCE(SUM(SIGN(s.qty)
                         * COALESCE(s.cost_value, ROUND(ABS(s.qty) * COALESCE(s.cost_rate, s.rate, 0), 2))), 0)
                  FROM tbl_stock_tran s
                 WHERE s.company_id = p_company
                   AND s.bcode = branch.bcode
                   AND s.tran_type = 'OPENING'
                   AND s.tran_date BETWEEN p_fy_start AND p_as_on) AS opening
          FROM branches branch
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
    SELECT 'ASSETS', 'Stock-in-Hand',
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN 'Closing stock (' || stock.branch_name || ')' ELSE 'Closing stock' END,
           stock.closing
      FROM stock CROSS JOIN branch_count
    UNION ALL
    SELECT 'LIABILITIES', grp,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN led || ' (' || branch_name || ')' ELSE led END,
           -net
      FROM bal CROSS JOIN branch_count
     WHERE nat = 'LIABILITY'
    UNION ALL
    SELECT 'LIABILITIES', 'Opening Stock',
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN 'Opening stock value (' || stock.branch_name || ')' ELSE 'Opening stock value' END,
           stock.opening
      FROM stock CROSS JOIN branch_count
    UNION ALL
    SELECT 'LIABILITIES', 'Profit & Loss A/c',
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN 'Profit for period (' || pl.branch_name || ')'
                ELSE 'Profit for period' END,
           pl.profit + stock.closing - stock.opening
      FROM pl
      JOIN stock ON stock.bcode = pl.bcode
      CROSS JOIN branch_count
    UNION ALL
    SELECT 'TOTAL ASSETS', NULL,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN tot.branch_name ELSE NULL END,
           tot.assets + stock.closing
      FROM tot
      JOIN stock ON stock.bcode = tot.bcode
      CROSS JOIN branch_count
    UNION ALL
    SELECT 'TOTAL LIABILITIES', NULL,
           CASE WHEN p_bcode IS NULL AND branch_count.total > 1
                THEN tot.branch_name ELSE NULL END,
           tot.liab + pl.profit + stock.closing
      FROM tot
      JOIN pl ON pl.bcode = tot.bcode
      JOIN stock ON stock.bcode = tot.bcode
      CROSS JOIN branch_count
$function$;

-- Check for every active branch of company 1 (if present): the balance sheet must balance and its
-- profit must equal the Profit & Loss net profit for the same financial year.
\echo 'Check (company 1, FY from acc_financial_year containing today): assets = liabilities, BS profit = P&L profit'
WITH fy AS (
    SELECT MIN(start_date) AS fy_start
      FROM acc_financial_year
     WHERE company_id = 1 AND CURRENT_DATE BETWEEN start_date AND end_date
), br AS (
    SELECT b.bcode FROM tbl_branch_master b WHERE b.company_id = 1 AND b.is_active
)
SELECT br.bcode,
       (SELECT bs_amount FROM fn_rpt_balance_sheet(1, fy.fy_start, CURRENT_DATE, br.bcode) WHERE bs_side = 'TOTAL ASSETS')      AS total_assets,
       (SELECT bs_amount FROM fn_rpt_balance_sheet(1, fy.fy_start, CURRENT_DATE, br.bcode) WHERE bs_side = 'TOTAL LIABILITIES') AS total_liabilities,
       (SELECT bs_amount FROM fn_rpt_balance_sheet(1, fy.fy_start, CURRENT_DATE, br.bcode) WHERE bs_group = 'Profit & Loss A/c') AS bs_profit,
       (SELECT pl_amount FROM fn_rpt_trading_pl(1, br.bcode, fy.fy_start, CURRENT_DATE) WHERE pl_section = 'NET PROFIT')       AS pl_profit
  FROM br CROSS JOIN fy
 WHERE fy.fy_start IS NOT NULL
 ORDER BY br.bcode;

\if :do_commit
COMMIT;
\echo '35: COMMITTED'
\else
ROLLBACK;
\echo '35: DRY RUN - rolled back. Re-run with -v do_commit=true to save.'
\endif
