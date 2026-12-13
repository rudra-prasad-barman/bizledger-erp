-- =====================================================================
-- 34_fix_posted_return_stock_cost.sql
-- Purpose : Script 33 (patch B) fixed the stock cost used by NEW sale / purchase returns. Returns
--           posted before it carry the original bill line's price as their stock cost (for a sale
--           return: the selling price), which overstates or understates stock value and gross profit.
--           This script recalculates cost_rate / cost_value of those existing return stock rows
--           from the original voucher's own stock movement - the same rule script 33 now uses.
--           Only stock rows of POSTED SALE_RETURN / PURCHASE_RETURN vouchers whose cost differs from
--           the original voucher's cost are changed. Quantities, rates, ledger entries and every other
--           table are not touched (bill posting writes no ledger line from cost).
--           Note: sales posted AFTER such a return used the moving average of that time; they are
--           not recalculated here.
-- Safe    : UPDATE tbl_stock_tran only. No DELETE / DROP / TRUNCATE. Re-runnable: a corrected row
--           no longer differs and is not touched again.
-- Run     : psql, after 33.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 34_fix_posted_return_stock_cost.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 34_fix_posted_return_stock_cost.sql
--           NOT part of FULL_DATABASE_BUILD.sql (a fresh database has no old returns). The owner decides
--           whether to run it on an existing database.
-- Rollback: the old and new cost of every changed row is listed in the output.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _cost34 ON COMMIT DROP AS
SELECT s.stock_tran_id, r.voucher_no, r.voucher_type, s.item_id, s.qty,
       s.cost_rate  AS old_cost_rate,  s.cost_value AS old_cost_value,
       ROUND(o.true_cost, 4)                    AS new_cost_rate,
       ROUND(ABS(s.qty) * ROUND(o.true_cost, 4), 2) AS new_cost_value
  FROM tbl_voucher_master r
  JOIN tbl_stock_tran s ON s.voucher_id = r.voucher_id AND s.company_id = r.company_id
  JOIN LATERAL (
        SELECT SUM(st.cost_value) / NULLIF(SUM(ABS(st.qty)), 0) AS true_cost
          FROM tbl_stock_tran st
         WHERE st.company_id = r.company_id
           AND st.voucher_id = r.original_voucher_id
           AND st.item_id = s.item_id) o ON o.true_cost IS NOT NULL
 WHERE r.voucher_type IN ('SALE_RETURN', 'PURCHASE_RETURN')
   AND r.voucher_status = 'POSTED'
   AND r.original_voucher_id IS NOT NULL
   AND s.cost_rate IS DISTINCT FROM ROUND(o.true_cost, 4);

\echo 'Return stock rows whose cost will change (old -> new):'
SELECT voucher_no, voucher_type, item_id, qty, old_cost_rate, new_cost_rate, old_cost_value, new_cost_value
  FROM _cost34 ORDER BY voucher_no, item_id;

-- tbl_stock_tran has the branch guard trigger: it needs an active ADMIN of the row's company as the
-- acting user (same approach as script 16). Set for this transaction only.
DO $$
DECLARE
    v_company INT;
    v_admin INT;
BEGIN
    FOR v_company IN
        SELECT DISTINCT s.company_id FROM tbl_stock_tran s JOIN _cost34 c ON c.stock_tran_id = s.stock_tran_id
    LOOP
        SELECT MIN(user_id) INTO v_admin
          FROM tbl_user_master
         WHERE company_id = v_company AND upper(btrim(user_role)) = 'ADMIN' AND is_active AND NOT islock;
        IF v_admin IS NULL THEN
            RAISE EXCEPTION 'Company % has no active ADMIN user to act as', v_company;
        END IF;
        PERFORM set_config('app.user_id', v_admin::TEXT, TRUE);
        PERFORM set_config('app.branch_bcode', '', TRUE);
        UPDATE tbl_stock_tran s
           SET cost_rate = c.new_cost_rate,
               cost_value = c.new_cost_value
          FROM _cost34 c
         WHERE s.stock_tran_id = c.stock_tran_id
           AND s.company_id = v_company;
    END LOOP;
END
$$;

\echo 'After update (must equal new_cost_rate above):'
SELECT c.voucher_no, s.item_id, s.cost_rate, s.cost_value
  FROM tbl_stock_tran s JOIN _cost34 c ON c.stock_tran_id = s.stock_tran_id
 ORDER BY c.voucher_no, s.item_id;

\if :do_commit
COMMIT;
\echo '34: COMMITTED'
\else
ROLLBACK;
\echo '34: DRY RUN - rolled back. Re-run with -v do_commit=true to save.'
\endif
