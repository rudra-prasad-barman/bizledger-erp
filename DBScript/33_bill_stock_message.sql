-- =====================================================================
-- 33_bill_stock_message.sql
-- Purpose : Two small corrections inside usp_bill_core, found by the QA run of 2026-12-06.
--           Patch A - stock message
--             The "Only X available" message was computed AFTER the bill line had already been
--             deducted (and then clamped to 0), so every oversell said "Only 0 available" even when
--             stock existed (QA: 6 Widget in stock, selling 1000 said "Only 0 PCS available").
--             It now shows the stock before this line (stock on the bill date + this line's qty).
--             When a bill is refused does NOT change.
--           Patch B - cost of returned goods
--             A return took its stock cost from the original bill line's PRICE
--             (AVG(COALESCE(rate_base, rate))). For a sale return that is the selling price, so a
--             Widget bought at 100 and sold at 150 came back into stock at 150: stock value and gross
--             profit were overstated by the margin. The cost now comes from the original voucher's
--             own stock movement (tbl_stock_tran.cost_value / qty) - the cost at which the goods
--             actually left (sale) or came in (purchase). The old value stays as the fallback when
--             the original voucher has no stock row.
--           Both usp_bill_core overloads are checked; only the full (bcode) version holds this code -
--           the others are thin wrappers and are reported as "nothing to patch". The live function
--           text is read with pg_get_functiondef, the expressions are replaced, and the function is
--           re-created with CREATE OR REPLACE (same signature, same owner).
--           Vouchers posted before this script keep the cost they were posted with.
-- Safe    : CREATE OR REPLACE PROCEDURE only. No DELETE / DROP / TRUNCATE. Re-runnable: a patch
--           already present is skipped.
-- Run     : psql, after 32.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 33_bill_stock_message.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 33_bill_stock_message.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: re-run the usp_bill_core definition from 08_schema_restructure.sql (and later scripts
--           that replaced it).
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

DO $$
DECLARE
    r RECORD;
    p RECORD;
    v_def TEXT;
    v_count INT;
    v_changed BOOLEAN;
BEGIN
    CREATE TEMP TABLE _patch33 (patch TEXT, old_text TEXT, new_text TEXT) ON COMMIT DROP;
    INSERT INTO _patch33 VALUES
      ('A stock message',
       'GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode),0)',
       'GREATEST(fn_get_stock_on(p_company_id,v_item.item_id,p_voucher_date,v_bcode)+v_qty,0)'),
      ('B return cost',
       'AVG(COALESCE(d.rate_base,d.rate)) AS cost_rate',
       'COALESCE((SELECT SUM(st.cost_value)/NULLIF(SUM(ABS(st.qty)),0) FROM tbl_stock_tran st WHERE st.company_id=p_company_id AND st.voucher_id=p_original_voucher_id AND st.item_id=v_item.item_id),AVG(COALESCE(d.rate_base,d.rate))) AS cost_rate');

    FOR r IN
        SELECT pr.oid, pr.pronargs
          FROM pg_proc pr
          JOIN pg_namespace n ON n.oid = pr.pronamespace
         WHERE n.nspname = 'public' AND pr.proname = 'usp_bill_core'
         ORDER BY pr.pronargs
    LOOP
        v_def := pg_get_functiondef(r.oid);
        v_changed := FALSE;
        FOR p IN SELECT * FROM _patch33 LOOP
            IF position(p.new_text IN v_def) > 0 THEN
                RAISE NOTICE 'usp_bill_core/% args: patch % already present - skipped', r.pronargs, p.patch;
                CONTINUE;
            END IF;
            v_count := (length(v_def) - length(replace(v_def, p.old_text, ''))) / length(p.old_text);
            IF v_count = 0 THEN
                RAISE NOTICE 'usp_bill_core/% args: patch % - nothing to patch', r.pronargs, p.patch;
                CONTINUE;
            END IF;
            v_def := replace(v_def, p.old_text, p.new_text);
            v_changed := TRUE;
            RAISE NOTICE 'usp_bill_core/% args: patch % applied (% place(s))', r.pronargs, p.patch, v_count;
        END LOOP;
        IF v_changed THEN
            EXECUTE v_def;
        END IF;
    END LOOP;
END
$$;

-- Check: the full usp_bill_core must hold both patches.
SELECT p.pronargs AS args,
       position('p_voucher_date,v_bcode)+v_qty,0)' IN p.prosrc) > 0 AS stock_message_patched,
       position('FROM tbl_stock_tran st WHERE st.company_id=p_company_id AND st.voucher_id=p_original_voucher_id' IN p.prosrc) > 0 AS return_cost_patched
  FROM pg_proc p
 WHERE p.proname = 'usp_bill_core'
 ORDER BY p.pronargs;

\if :do_commit
COMMIT;
\echo '33: COMMITTED'
\else
ROLLBACK;
\echo '33: DRY RUN - rolled back. Re-run with -v do_commit=true to save.'
\endif
