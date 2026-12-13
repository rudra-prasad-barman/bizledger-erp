-- Step 3: mixed-unit item pack definitions and server-side conversion functions.
-- Date: 2026-12-05
-- Rollback note: no destructive rollback is defined; restore from the Step 1 backup if needed.

BEGIN;

ALTER TABLE tbl_voucher_item_details
    ADD COLUMN IF NOT EXISTS rate_base NUMERIC(14,4);

ALTER TABLE tbl_item_master
    ADD COLUMN IF NOT EXISTS purchase_rate_unit_id INT,
    ADD COLUMN IF NOT EXISTS sale_rate_unit_id INT;

UPDATE tbl_item_master
   SET purchase_rate_unit_id = primary_unit_id
 WHERE purchase_rate_unit_id IS NULL;
UPDATE tbl_item_master
   SET sale_rate_unit_id = primary_unit_id
 WHERE sale_rate_unit_id IS NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname='fk_item_purchase_rate_unit_company'
           AND conrelid='tbl_item_master'::regclass)
    THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT fk_item_purchase_rate_unit_company
            FOREIGN KEY (company_id,purchase_rate_unit_id)
            REFERENCES tbl_unit_master(company_id,unit_id);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname='fk_item_sale_rate_unit_company'
           AND conrelid='tbl_item_master'::regclass)
    THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT fk_item_sale_rate_unit_company
            FOREIGN KEY (company_id,sale_rate_unit_id)
            REFERENCES tbl_unit_master(company_id,unit_id);
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS tbl_item_unit_pack (
    item_pack_id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id INT NOT NULL,
    item_id INT NOT NULL,
    unit_id INT NOT NULL,
    base_qty NUMERIC(14,4) NOT NULL CHECK (base_qty > 0),
    sort_rank INT NOT NULL,
    is_default_sale_unit BOOLEAN NOT NULL DEFAULT FALSE,
    is_default_purchase_unit BOOLEAN NOT NULL DEFAULT FALSE,
    UNIQUE (company_id, item_id, unit_id),
    CONSTRAINT fk_item_unit_pack_company FOREIGN KEY (company_id)
        REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    CONSTRAINT fk_item_unit_pack_item FOREIGN KEY (company_id, item_id)
        REFERENCES tbl_item_master(company_id, item_id) ON DELETE CASCADE,
    CONSTRAINT fk_item_unit_pack_unit FOREIGN KEY (company_id, unit_id)
        REFERENCES tbl_unit_master(company_id, unit_id)
);

CREATE TABLE IF NOT EXISTS tbl_item_unit_pack_migration_report (
    company_id INT NOT NULL,
    item_id INT NOT NULL,
    item_name TEXT NOT NULL,
    primary_unit TEXT,
    secondary_unit TEXT,
    legacy_conversion NUMERIC(14,4),
    inferred_base_unit TEXT,
    status TEXT NOT NULL,
    message TEXT NOT NULL,
    PRIMARY KEY (company_id, item_id)
);

DO $$
DECLARE
    v_item RECORD;
    v_base_unit_id INT;
    v_pack_unit_id INT;
    v_base_symbol TEXT;
    v_pack_symbol TEXT;
    v_base_qty NUMERIC(14,4);
    v_factor NUMERIC(14,4);
BEGIN
    FOR v_item IN
        SELECT i.company_id, i.item_id, i.item_name, i.primary_unit, i.secondary_unit,
               i.conversion_factor, i.primary_unit_id, i.secondary_unit_id,
               i.purchase_rate_unit_id, i.sale_rate_unit_id
          FROM tbl_item_master i
    LOOP
        v_factor := v_item.conversion_factor;
        v_base_unit_id := NULL;
        v_pack_unit_id := NULL;
        v_base_symbol := NULL;
        v_pack_symbol := NULL;
        v_base_qty := NULL;

        IF v_item.secondary_unit_id IS NOT NULL AND v_factor IS NOT NULL AND v_factor >= 1 THEN
            v_base_unit_id := v_item.secondary_unit_id;
            v_base_symbol := v_item.secondary_unit;
            v_pack_unit_id := v_item.primary_unit_id;
            v_pack_symbol := v_item.primary_unit;
            v_base_qty := v_factor;
        ELSE
            v_base_unit_id := v_item.primary_unit_id;
            v_base_symbol := v_item.primary_unit;
            IF v_item.secondary_unit_id IS NOT NULL AND v_factor IS NOT NULL AND v_factor > 0
               AND v_factor < 1 THEN
                v_pack_unit_id := v_item.secondary_unit_id;
                v_pack_symbol := v_item.secondary_unit;
                v_base_qty := 1 / v_factor;
            END IF;
        END IF;

        IF v_base_unit_id IS NULL THEN
            SELECT unit_id, unit_symbol INTO v_base_unit_id, v_base_symbol
              FROM tbl_unit_master
             WHERE company_id = v_item.company_id
               AND upper(unit_symbol) = upper(v_item.primary_unit)
               AND is_active
             LIMIT 1;
        END IF;

        IF v_base_unit_id IS NOT NULL THEN
            INSERT INTO tbl_item_unit_pack (
                company_id, item_id, unit_id, base_qty, sort_rank,
                is_default_sale_unit, is_default_purchase_unit)
            VALUES (
                v_item.company_id, v_item.item_id, v_base_unit_id, 1, 1,
                COALESCE(v_item.sale_rate_unit_id = v_base_unit_id, FALSE),
                COALESCE(v_item.purchase_rate_unit_id = v_base_unit_id, FALSE))
            ON CONFLICT (company_id, item_id, unit_id) DO UPDATE
               SET base_qty = EXCLUDED.base_qty,
                   sort_rank = EXCLUDED.sort_rank,
                   is_default_sale_unit = EXCLUDED.is_default_sale_unit,
                   is_default_purchase_unit = EXCLUDED.is_default_purchase_unit;
        END IF;

        IF v_pack_unit_id IS NOT NULL AND v_base_qty IS NOT NULL THEN
            INSERT INTO tbl_item_unit_pack (
                company_id, item_id, unit_id, base_qty, sort_rank,
                is_default_sale_unit, is_default_purchase_unit)
            VALUES (
                v_item.company_id, v_item.item_id, v_pack_unit_id, v_base_qty, 20,
                COALESCE(v_item.sale_rate_unit_id = v_pack_unit_id, FALSE),
                COALESCE(v_item.purchase_rate_unit_id = v_pack_unit_id, FALSE))
            ON CONFLICT (company_id, item_id, unit_id) DO UPDATE
               SET base_qty = EXCLUDED.base_qty,
                   sort_rank = EXCLUDED.sort_rank,
                   is_default_sale_unit = EXCLUDED.is_default_sale_unit,
                   is_default_purchase_unit = EXCLUDED.is_default_purchase_unit;
        END IF;

        INSERT INTO tbl_item_unit_pack_migration_report (
            company_id, item_id, item_name, primary_unit, secondary_unit,
            legacy_conversion, inferred_base_unit, status, message)
        VALUES (
            v_item.company_id, v_item.item_id, v_item.item_name,
            v_item.primary_unit, v_item.secondary_unit, v_factor, v_base_symbol,
            CASE
                WHEN v_base_unit_id IS NULL THEN 'ERROR'
                WHEN v_item.secondary_unit_id IS NOT NULL
                     AND (v_factor IS NULL OR v_factor <= 0) THEN 'INCONSISTENT'
                WHEN v_item.secondary_unit_id IS NULL THEN 'OK'
                ELSE 'REVIEW'
            END,
            CASE
                WHEN v_base_unit_id IS NULL THEN 'No matching active primary unit was found.'
                WHEN v_item.secondary_unit_id IS NOT NULL
                     AND (v_factor IS NULL OR v_factor <= 0) THEN 'Secondary unit exists without a valid conversion factor.'
                WHEN v_item.secondary_unit_id IS NULL THEN 'Only the base unit was migrated.'
                ELSE 'Legacy conversion_factor=' || v_factor::TEXT ||
                     '; verify 1 ' || v_pack_symbol || ' = ' || v_base_qty::TEXT ||
                     ' ' || v_base_symbol || ' in Product master.'
            END)
        ON CONFLICT (company_id, item_id) DO UPDATE
           SET item_name = EXCLUDED.item_name,
               primary_unit = EXCLUDED.primary_unit,
               secondary_unit = EXCLUDED.secondary_unit,
               legacy_conversion = EXCLUDED.legacy_conversion,
               inferred_base_unit = EXCLUDED.inferred_base_unit,
               status = EXCLUDED.status,
               message = EXCLUDED.message;
    END LOOP;
END $$;

CREATE OR REPLACE FUNCTION fn_to_base_qty(
    p_company_id INT, p_item_id INT, p_unit_id INT, p_qty NUMERIC)
RETURNS NUMERIC(14,3) LANGUAGE sql STABLE AS $$
    SELECT ROUND(COALESCE(p_qty, 0) * pack.base_qty, 3)::NUMERIC(14,3)
      FROM tbl_item_unit_pack pack
     WHERE pack.company_id = p_company_id
       AND pack.item_id = p_item_id
       AND pack.unit_id = p_unit_id
    LIMIT 1
$$;

CREATE OR REPLACE FUNCTION fn_from_base_qty(
    p_company_id INT, p_item_id INT, p_unit_id INT, p_base_qty NUMERIC)
RETURNS NUMERIC(14,3) LANGUAGE sql STABLE AS $$
    SELECT ROUND(p_base_qty / pack.base_qty, 3)::NUMERIC(14,3)
      FROM tbl_item_unit_pack pack
     WHERE pack.company_id = p_company_id
       AND pack.item_id = p_item_id
       AND pack.unit_id = p_unit_id
    LIMIT 1
$$;

CREATE OR REPLACE FUNCTION fn_format_pack(
    p_company_id INT, p_item_id INT, p_base_qty NUMERIC)
RETURNS TEXT LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_remaining NUMERIC(14,4) := COALESCE(p_base_qty, 0);
    v_pack RECORD;
    v_count NUMERIC(14,4);
    v_whole NUMERIC(14,4);
    v_parts TEXT[] := '{}';
    v_sign TEXT := '';
    v_symbol TEXT;
    v_places SMALLINT;
BEGIN
    IF v_remaining < 0 THEN
        v_sign := '-';
        v_remaining := ABS(v_remaining);
    END IF;

    FOR v_pack IN
        SELECT pack.base_qty, u.unit_symbol, u.decimal_places
          FROM tbl_item_unit_pack pack
          JOIN tbl_unit_master u
            ON u.company_id = pack.company_id AND u.unit_id = pack.unit_id
         WHERE pack.company_id = p_company_id
           AND pack.item_id = p_item_id
           AND pack.base_qty > 1
         ORDER BY pack.base_qty DESC, pack.sort_rank ASC
    LOOP
        v_count := FLOOR(v_remaining / v_pack.base_qty);
        IF v_count > 0 THEN
            v_parts := array_append(v_parts,
                TRIM(TO_CHAR(v_count, 'FM999999999999999')) || ' ' || v_pack.unit_symbol);
            v_remaining := v_remaining - v_count * v_pack.base_qty;
        END IF;
    END LOOP;

    SELECT u.unit_symbol, u.decimal_places
      INTO v_symbol, v_places
      FROM tbl_item_unit_pack pack
      JOIN tbl_unit_master u
        ON u.company_id = pack.company_id AND u.unit_id = pack.unit_id
     WHERE pack.company_id = p_company_id
       AND pack.item_id = p_item_id
       AND pack.base_qty = 1
     LIMIT 1;

    IF COALESCE(array_length(v_parts, 1), 0) = 0 OR v_remaining > 0 THEN
        IF v_remaining = TRUNC(v_remaining) THEN
            v_parts := array_append(v_parts,
                TRIM(TO_CHAR(v_remaining, 'FM999999999999999')) || ' ' ||
                COALESCE(v_symbol, ''));
        ELSE
            v_parts := array_append(v_parts,
                TRIM(TO_CHAR(v_remaining, 'FM999999999999999.' ||
                    REPEAT('0', GREATEST(COALESCE(v_places, 3), 0)))) || ' ' ||
                COALESCE(v_symbol, ''));
        END IF;
    END IF;

    IF COALESCE(v_sign, '') = '-' THEN
        RETURN '-' || array_to_string(v_parts, ', ');
    END IF;
    IF COALESCE(p_base_qty, 0) = 0 THEN
        RETURN '0 ' || COALESCE(v_symbol, '');
    END IF;
    RETURN array_to_string(v_parts, ', ');
END $$;

COMMIT;
