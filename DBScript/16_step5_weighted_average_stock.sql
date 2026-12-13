-- Step 5: weighted-average stock cost, valuation and backfill report.
-- Date: 2026-12-05
-- Rollback note: restore from the Step 1 backup if needed; no destructive rollback is defined.

BEGIN;

ALTER TABLE tbl_stock_tran
    ADD COLUMN IF NOT EXISTS cost_rate NUMERIC(14,4),
    ADD COLUMN IF NOT EXISTS cost_value NUMERIC(14,2);

CREATE TABLE IF NOT EXISTS tbl_stock_cost_backfill_report (
    company_id INT NOT NULL,
    item_id INT NOT NULL,
    bcode VARCHAR(20) NOT NULL,
    item_name TEXT NOT NULL,
    status TEXT NOT NULL,
    opening_qty NUMERIC(14,3),
    closing_qty NUMERIC(14,3),
    ending_avg_cost NUMERIC(14,4),
    negative_movement_count INT NOT NULL DEFAULT 0,
    message TEXT NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (company_id, item_id, bcode)
);

DO $$
DECLARE
    v_scope RECORD;
    v_move RECORD;
    v_qty NUMERIC(14,3);
    v_avg NUMERIC(14,4) := 0;
    v_old_qty NUMERIC(14,3) := 0;
    v_cost NUMERIC(14,4);
    v_negative_count INT := 0;
    v_item_name TEXT;
BEGIN
    PERFORM set_config('app.user_id', '1', TRUE);
    PERFORM set_config('app.branch_bcode', '', TRUE);
    FOR v_scope IN
        SELECT DISTINCT company_id,item_id,bcode
          FROM tbl_stock_tran
        ORDER BY company_id,item_id,bcode
    LOOP
        PERFORM set_config('app.branch_bcode', v_scope.bcode, TRUE);
        v_old_qty := 0;
        v_avg := 0;
        v_negative_count := 0;
        SELECT item_name INTO v_item_name
          FROM tbl_item_master
         WHERE company_id=v_scope.company_id AND item_id=v_scope.item_id;

        FOR v_move IN
            SELECT s.*, i.item_name
              FROM tbl_stock_tran s
              JOIN tbl_item_master i
                ON i.company_id=s.company_id AND i.item_id=s.item_id
             WHERE s.company_id=v_scope.company_id
               AND s.item_id=v_scope.item_id
               AND s.bcode=v_scope.bcode
             ORDER BY s.tran_date,s.stock_tran_id
        LOOP
            v_qty := v_move.qty;

            IF v_qty > 0 THEN
                IF v_move.tran_type='OPENING' THEN
                    v_cost := COALESCE(v_move.rate, 0)::NUMERIC(14,4);
                ELSE
                    v_cost := COALESCE(
                        (SELECT ld.rate_base
                           FROM tbl_voucher_item_details ld
                          WHERE ld.line_id=v_move.line_id),
                        v_move.rate,
                        v_avg,
                        0)::NUMERIC(14,4);
                END IF;

                IF v_old_qty <= 0 THEN
                    v_avg := v_cost;
                ELSE
                    v_avg := ROUND(
                        ((v_old_qty*v_avg)+(v_qty*v_cost))/(v_old_qty+v_qty),
                        4);
                END IF;
            ELSE
                v_cost := v_avg;
            END IF;

            UPDATE tbl_stock_tran
               SET cost_rate=v_cost,
                   cost_value=ROUND(ABS(v_qty)*v_cost,2)
             WHERE stock_tran_id=v_move.stock_tran_id;

            v_old_qty := v_old_qty + v_qty;
            IF v_old_qty < 0 THEN
                v_negative_count := v_negative_count + 1;
            END IF;
        END LOOP;

        INSERT INTO tbl_stock_cost_backfill_report (
            company_id,item_id,bcode,item_name,status,
            opening_qty,closing_qty,ending_avg_cost,
            negative_movement_count,message)
        SELECT v_scope.company_id,v_scope.item_id,v_scope.bcode,
               v_item_name,
               CASE WHEN v_negative_count>0 THEN 'NEGATIVE_HISTORY' ELSE 'OK' END,
               COALESCE((SELECT SUM(qty) FROM tbl_stock_tran
                          WHERE company_id=v_scope.company_id AND item_id=v_scope.item_id
                            AND bcode=v_scope.bcode AND tran_date<
                              (SELECT MIN(tran_date) FROM tbl_stock_tran
                               WHERE company_id=v_scope.company_id AND item_id=v_scope.item_id
                                 AND bcode=v_scope.bcode)),0),
               v_old_qty,v_avg,v_negative_count,
               CASE WHEN v_negative_count>0
                    THEN 'History reached negative stock '||v_negative_count||' time(s).'
                    ELSE 'Weighted-average replay completed.' END
        ON CONFLICT (company_id,item_id,bcode) DO UPDATE
           SET item_name=EXCLUDED.item_name,status=EXCLUDED.status,
               closing_qty=EXCLUDED.closing_qty,
               ending_avg_cost=EXCLUDED.ending_avg_cost,
               negative_movement_count=EXCLUDED.negative_movement_count,
               message=EXCLUDED.message,created_at=now();
    END LOOP;
END $$;

CREATE OR REPLACE FUNCTION fn_item_avg_cost(
    p_company INT, p_item INT, p_bcode TEXT, p_as_on DATE)
RETURNS NUMERIC(14,4) LANGUAGE plpgsql STABLE AS $$
DECLARE v_qty NUMERIC(14,3) := 0;
        v_avg NUMERIC(14,4) := 0;
        v_move RECORD;
BEGIN
    FOR v_move IN
        SELECT qty,COALESCE(cost_rate,
            CASE WHEN qty>0 THEN COALESCE(rate,0)::NUMERIC(14,4) ELSE v_avg END) AS cost
          FROM tbl_stock_tran
         WHERE company_id=p_company AND item_id=p_item
           AND (p_bcode IS NULL OR bcode=p_bcode)
           AND tran_date<=COALESCE(p_as_on,CURRENT_DATE)
         ORDER BY tran_date,stock_tran_id
    LOOP
        IF v_move.qty>0 THEN
            IF v_qty<=0 THEN
                v_avg:=v_move.cost;
            ELSE
                v_avg:=ROUND(((v_qty*v_avg)+(v_move.qty*v_move.cost))/(v_qty+v_move.qty),4);
            END IF;
        END IF;
        v_qty:=v_qty+v_move.qty;
    END LOOP;
    RETURN COALESCE(v_avg,0);
END $$;

CREATE OR REPLACE FUNCTION fn_stock_valuation(
    p_company INT, p_bcode TEXT, p_as_on DATE)
RETURNS TABLE (
    item_id INT,
    item_name TEXT,
    base_unit TEXT,
    base_qty NUMERIC,
    pack_text TEXT,
    avg_cost NUMERIC,
    stock_value NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT i.item_id,i.item_name::TEXT,
           COALESCE(base_unit.unit_symbol,i.primary_unit)::TEXT,
           fn_get_stock_on(p_company,i.item_id,COALESCE(p_as_on,CURRENT_DATE),p_bcode),
           fn_format_pack(p_company,i.item_id,
               fn_get_stock_on(p_company,i.item_id,COALESCE(p_as_on,CURRENT_DATE),p_bcode)),
           fn_item_avg_cost(p_company,i.item_id,p_bcode,COALESCE(p_as_on,CURRENT_DATE)),
           ROUND(fn_get_stock_on(p_company,i.item_id,COALESCE(p_as_on,CURRENT_DATE),p_bcode)
                 * fn_item_avg_cost(p_company,i.item_id,p_bcode,COALESCE(p_as_on,CURRENT_DATE)),2)
      FROM tbl_item_master i
      LEFT JOIN tbl_item_unit_pack pack
        ON pack.company_id=i.company_id AND pack.item_id=i.item_id AND pack.base_qty=1
      LEFT JOIN tbl_unit_master base_unit
        ON base_unit.company_id=i.company_id AND base_unit.unit_id=pack.unit_id
     WHERE i.company_id=p_company AND i.is_active
     ORDER BY i.item_name
$$;

CREATE OR REPLACE FUNCTION fn_has_negative_stock_after(
    p_company INT,p_item INT,p_bcode TEXT,p_as_on DATE)
RETURNS BOOLEAN LANGUAGE plpgsql STABLE AS $$
DECLARE v_running NUMERIC(14,3):=COALESCE(
        (SELECT SUM(qty) FROM tbl_stock_tran
          WHERE company_id=p_company AND item_id=p_item
            AND (p_bcode IS NULL OR bcode=p_bcode)
            AND tran_date<p_as_on),0);
        v_move RECORD;
BEGIN
    FOR v_move IN
        SELECT tran_date,qty
          FROM tbl_stock_tran
         WHERE company_id=p_company AND item_id=p_item
           AND (p_bcode IS NULL OR bcode=p_bcode)
           AND tran_date>=p_as_on
         ORDER BY tran_date,stock_tran_id
    LOOP
        v_running := v_running + v_move.qty;
        IF v_running<0 THEN
            RETURN TRUE;
        END IF;
    END LOOP;
    RETURN FALSE;
END $$;

COMMIT;
