-- Report HSN quantities in the unit shown beside them.
-- Reapplying this migration is safe.

BEGIN;

CREATE OR REPLACE FUNCTION fn_rpt_gst_hsn(
    p_company INT, p_direction TEXT, p_from DATE, p_to DATE, p_bcode TEXT DEFAULT NULL)
RETURNS TABLE (hsn_code TEXT, hsn_description TEXT, hsn_uqc TEXT, hsn_qty NUMERIC,
               hsn_taxable NUMERIC, hsn_cgst NUMERIC, hsn_sgst NUMERIC,
               hsn_igst NUMERIC, hsn_total_tax NUMERIC)
LANGUAGE sql STABLE AS $$
    SELECT COALESCE(i.hsn_sac_code, 'NA')::TEXT,
           i.item_name::TEXT,
           i.primary_unit::TEXT,
           SUM(d.qty_primary / COALESCE(NULLIF(primary_pack.base_qty, 0), 1)),
           SUM(d.taxable_value),
           SUM(d.cgst_amount),
           SUM(d.sgst_amount),
           SUM(d.igst_amount),
           SUM(d.cgst_amount + d.sgst_amount + d.igst_amount)
      FROM tbl_voucher_item_details d
      JOIN tbl_voucher_master v ON v.voucher_id = d.voucher_id
      JOIN tbl_item_master i ON i.item_id = d.item_id
      LEFT JOIN tbl_item_unit_pack primary_pack
        ON primary_pack.company_id = i.company_id
       AND primary_pack.item_id = i.item_id
       AND primary_pack.unit_id = i.primary_unit_id
     WHERE v.company_id = p_company
       AND v.voucher_status = 'POSTED'
       AND v.voucher_type = p_direction
       AND v.voucher_date BETWEEN p_from AND p_to
       AND (p_bcode IS NULL OR v.bcode = p_bcode)
     GROUP BY 1, 2, 3, primary_pack.base_qty
     ORDER BY 1, 2
$$;

COMMIT;
