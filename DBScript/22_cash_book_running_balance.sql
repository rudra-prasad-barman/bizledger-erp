-- Align Cash Book display order with the running-balance calculation.
-- Reapplying this migration is safe.

BEGIN;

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
    SELECT report_rows.cb_date,report_rows.cb_voucher_no,report_rows.cb_voucher_type,
           report_rows.cb_ledger_id,report_rows.cb_ledger_name,report_rows.cb_dr,report_rows.cb_cr,
           report_rows.cb_balance,report_rows.cb_narration,report_rows.cb_negative
      FROM (
        SELECT p_from AS cb_date,'OPENING'::TEXT AS cb_voucher_no,'OPENING'::TEXT AS cb_voucher_type,
               NULL::INT AS cb_ledger_id,'Cash in hand'::TEXT AS cb_ledger_name,
               0::NUMERIC AS cb_dr,0::NUMERIC AS cb_cr,v_opening AS cb_balance,
               'Opening balance'::TEXT AS cb_narration,(v_opening<0) AS cb_negative,
               0::BIGINT AS sort_order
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
                 OVER (ORDER BY m.tran_date,m.tran_id))<0,
               m.tran_id::BIGINT
          FROM wacc_tran m
          JOIN acc_ledger l ON l.ledger_id=m.ledger_id AND l.company_id=m.company_id
          JOIN acc_account_group g ON g.group_id=l.group_id AND g.company_id=l.company_id
          LEFT JOIN tbl_voucher_master v ON v.voucher_id=m.voucher_id AND v.company_id=m.company_id
         WHERE m.company_id=p_company
           AND g.group_name='Cash-in-Hand'
           AND m.tran_date BETWEEN p_from AND p_to
           AND (p_bcode IS NULL OR m.bcode=p_bcode)
      ) AS report_rows
     ORDER BY report_rows.cb_date,report_rows.sort_order;
END $$;

COMMIT;
