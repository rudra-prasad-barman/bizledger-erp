-- Step 4: payment split, udhar, nearest-rupee and discount validation helpers.
-- Date: 2026-12-05
-- Rollback note: restore from the Step 1 backup if needed; no destructive rollback is defined.

BEGIN;

CREATE OR REPLACE FUNCTION fn_nearest_rupee(p_amount NUMERIC)
RETURNS NUMERIC(14,2) LANGUAGE sql IMMUTABLE AS $$
    SELECT ROUND(COALESCE(p_amount, 0), 0)::NUMERIC(14,2)
$$;

CREATE OR REPLACE FUNCTION fn_validate_bill_payment_splits(
    p_bill_total NUMERIC,
    p_payment_splits JSONB)
RETURNS NUMERIC(14,2) LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_paid NUMERIC(14,2) := 0;
    v_split RECORD;
    v_amount NUMERIC(14,2);
    v_mode_type TEXT;
BEGIN
    IF p_bill_total IS NULL OR p_bill_total < 0 THEN
        RAISE EXCEPTION 'Bill total must be zero or positive';
    END IF;
    IF p_payment_splits IS NOT NULL THEN
        IF jsonb_typeof(p_payment_splits) <> 'array' THEN
            RAISE EXCEPTION 'Payment splits must be a JSON array';
        END IF;
        FOR v_split IN
            SELECT value AS j FROM jsonb_array_elements(p_payment_splits)
        LOOP
            v_amount := (v_split.j->>'amount')::NUMERIC;
            IF v_amount IS NULL OR v_amount < 0 OR v_amount <> fn_get_round2(v_amount) THEN
                RAISE EXCEPTION 'Paid amounts must be zero or positive and limited to two decimal places';
            END IF;
            SELECT mode_type INTO v_mode_type
              FROM tbl_payment_mode
             WHERE mode_id=(v_split.j->>'payment_mode_id')::INT
               AND is_active;
            IF NOT FOUND THEN
                RAISE EXCEPTION 'Choose an active payment mode';
            END IF;
            IF v_mode_type <> 'CREDIT' THEN
                v_paid := v_paid + v_amount;
            END IF;
        END LOOP;
    END IF;
    IF v_paid > p_bill_total THEN
        RAISE EXCEPTION 'Payment splits exceed the bill total';
    END IF;
    RETURN fn_get_round2(p_bill_total - v_paid);
END $$;

CREATE OR REPLACE FUNCTION fn_party_credit_warning(
    p_company_id INT, p_bill_type TEXT, p_party_id INT, p_udhar NUMERIC)
RETURNS TEXT LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_limit NUMERIC(14,2);
    v_days INT;
    v_party_name TEXT;
BEGIN
    IF p_udhar IS NULL OR p_udhar <= 0 THEN
        RETURN NULL;
    END IF;
    IF p_bill_type='SALE' THEN
        SELECT m.customer_name,d.credit_limit,d.credit_days
          INTO v_party_name,v_limit,v_days
          FROM tbl_customer_master m
          LEFT JOIN tbl_customer_details d
            ON d.company_id=m.company_id AND d.customer_id=m.customer_id
         WHERE m.company_id=p_company_id AND m.customer_id=p_party_id;
    ELSE
        SELECT m.vendor_name,NULL::NUMERIC,d.credit_days
          INTO v_party_name,v_limit,v_days
          FROM tbl_vendor_master m
          LEFT JOIN tbl_vendor_details d
            ON d.company_id=m.company_id AND d.vendor_id=m.vendor_id
         WHERE m.company_id=p_company_id AND m.vendor_id=p_party_id;
    END IF;
    IF v_party_name IS NULL THEN
        RETURN 'A real customer or vendor is required when Udhar is greater than zero.';
    END IF;
    IF upper(v_party_name) LIKE '%CASH CUSTOMER%' OR upper(v_party_name)='WALK-IN' THEN
        RETURN 'Walk-in / Cash Customer cannot be used when Udhar is greater than zero.';
    END IF;
    IF p_bill_type='SALE' AND COALESCE(v_limit,0) > 0 AND p_udhar > v_limit THEN
        RETURN 'Warning: Udhar exceeds the party credit limit.';
    END IF;
    IF COALESCE(v_days,0) > 0 THEN
        RETURN 'Warning: payment is due within ' || v_days || ' credit days.';
    END IF;
    RETURN NULL;
END $$;

COMMIT;
