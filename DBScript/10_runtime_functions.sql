-- Post-restructure voucher finalization. Apply after 08_schema_restructure.sql.
-- Kept separate so an existing migrated database can receive this change safely.

CREATE OR REPLACE FUNCTION fn_post_finish(
    p_voucher BIGINT, p_taxable NUMERIC, p_cgst NUMERIC, p_sgst NUMERIC,
    p_igst NUMERIC, p_round_off NUMERIC, p_total NUMERIC, p_eway BOOLEAN)
RETURNS VOID LANGUAGE plpgsql AS $$
BEGIN
    PERFORM fn_check_voucher_balance(p_voucher);
    UPDATE tbl_voucher_master
       SET taxable_amount=p_taxable,
           cgst_amount=p_cgst,
           sgst_amount=p_sgst,
           igst_amount=p_igst,
           round_off_amount=p_round_off,
           transaction_amount=p_total,
           paid_amount=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN 0
               ELSE p_total
           END,
           balance_due=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN p_total
               ELSE 0
           END,
           payment_status=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN')
                   THEN CASE WHEN p_total=0 THEN 'PAID' ELSE 'UNPAID' END
               ELSE 'PAID'
           END,
           amount_in_words=fn_get_amount_words(p_total),
           eway_bill_required=p_eway,
           voucher_status='POSTED'
     WHERE voucher_id=p_voucher;
END $$;
