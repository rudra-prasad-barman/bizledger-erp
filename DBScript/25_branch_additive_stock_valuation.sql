-- Value consolidated stock as the sum of branch-level weighted-average values.
-- Reapplying this migration is safe.

BEGIN;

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
    SELECT i.item_id,
           i.item_name::TEXT,
           COALESCE(base_unit.unit_symbol, i.primary_unit)::TEXT,
           stock.base_qty,
           fn_format_pack(p_company, i.item_id, stock.base_qty),
           stock.avg_cost,
           stock.stock_value
      FROM tbl_item_master i
      LEFT JOIN tbl_item_unit_pack pack
        ON pack.company_id = i.company_id
       AND pack.item_id = i.item_id
       AND pack.base_qty = 1
      LEFT JOIN tbl_unit_master base_unit
        ON base_unit.company_id = i.company_id
       AND base_unit.unit_id = pack.unit_id
      CROSS JOIN LATERAL (
          SELECT COALESCE(SUM(branch_stock.base_qty), 0) AS base_qty,
                 CASE WHEN COALESCE(SUM(branch_stock.base_qty), 0) = 0 THEN 0
                      ELSE ROUND(
                          SUM(branch_stock.base_qty * branch_stock.avg_cost)
                          / SUM(branch_stock.base_qty), 4)
                 END AS avg_cost,
                 COALESCE(SUM(ROUND(
                     branch_stock.base_qty * branch_stock.avg_cost, 2)), 0) AS stock_value
            FROM tbl_branch_master b
            CROSS JOIN LATERAL (
                SELECT fn_get_stock_on(
                           p_company, i.item_id, COALESCE(p_as_on, CURRENT_DATE), b.bcode)
                           AS base_qty,
                       fn_item_avg_cost(
                           p_company, i.item_id, b.bcode, COALESCE(p_as_on, CURRENT_DATE))
                           AS avg_cost
            ) branch_stock
           WHERE b.company_id = i.company_id
             AND (p_bcode IS NULL OR b.bcode = p_bcode)
      ) stock
     WHERE i.company_id = p_company
       AND i.is_active
     ORDER BY i.item_name
$$;

COMMIT;
