-- GST configuration and vehicle-management additions for an existing bizledger schema.
BEGIN;

ALTER TABLE tbl_company_details
    ADD COLUMN IF NOT EXISTS gst_registration_type VARCHAR(20) NOT NULL DEFAULT 'REGULAR',
    ADD COLUMN IF NOT EXISTS enable_gst BOOLEAN NOT NULL DEFAULT TRUE,
    ADD COLUMN IF NOT EXISTS eway_bill_threshold NUMERIC(14,2) NOT NULL DEFAULT 50000,
    ADD COLUMN IF NOT EXISTS enable_reverse_charge BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS composition_tax_rate NUMERIC(5,2) NOT NULL DEFAULT 0;

UPDATE tbl_company_details
   SET gst_registration_type = CASE
           WHEN gst_registration_type IN ('REGULAR', 'COMPOSITION', 'UNREGISTERED')
               THEN gst_registration_type ELSE 'REGULAR' END,
       enable_gst = COALESCE(enable_gst, TRUE),
       eway_bill_threshold = COALESCE(eway_bill_threshold, 50000),
       enable_reverse_charge = COALESCE(enable_reverse_charge, FALSE),
       composition_tax_rate = COALESCE(composition_tax_rate, 0);

ALTER TABLE tbl_company_details
    ALTER COLUMN gst_registration_type SET DEFAULT 'REGULAR',
    ALTER COLUMN gst_registration_type SET NOT NULL,
    ALTER COLUMN enable_gst SET DEFAULT TRUE,
    ALTER COLUMN enable_gst SET NOT NULL,
    ALTER COLUMN eway_bill_threshold SET DEFAULT 50000,
    ALTER COLUMN eway_bill_threshold SET NOT NULL,
    ALTER COLUMN enable_reverse_charge SET DEFAULT FALSE,
    ALTER COLUMN enable_reverse_charge SET NOT NULL,
    ALTER COLUMN composition_tax_rate SET DEFAULT 0,
    ALTER COLUMN composition_tax_rate SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_company_gst_registration_type') THEN
        ALTER TABLE tbl_company_details
            ADD CONSTRAINT ck_company_gst_registration_type
            CHECK (gst_registration_type IN ('REGULAR', 'COMPOSITION', 'UNREGISTERED'));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_company_eway_bill_threshold') THEN
        ALTER TABLE tbl_company_details
            ADD CONSTRAINT ck_company_eway_bill_threshold CHECK (eway_bill_threshold >= 0);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_company_composition_tax_rate') THEN
        ALTER TABLE tbl_company_details
            ADD CONSTRAINT ck_company_composition_tax_rate CHECK (composition_tax_rate >= 0);
    END IF;
END $$;

INSERT INTO acc_tax_rate_master (
    company_id, tax_type_label, gst_rate, cgst_rate, sgst_rate, igst_rate, is_active
)
SELECT c.company_id, slabs.tax_type_label, slabs.gst_rate,
       slabs.gst_rate / 2, slabs.gst_rate / 2, slabs.gst_rate, TRUE
  FROM tbl_company_profile c
 CROSS JOIN (VALUES
    ('GST 0%', 0.00::NUMERIC),
    ('GST 5%', 5.00::NUMERIC),
    ('GST 12%', 12.00::NUMERIC),
    ('GST 18%', 18.00::NUMERIC),
    ('GST 28%', 28.00::NUMERIC)
 ) AS slabs(tax_type_label, gst_rate)
ON CONFLICT (company_id, tax_type_label) DO NOTHING;

ALTER TABLE tbl_item_master
    ADD COLUMN IF NOT EXISTS gst_nature VARCHAR(20) NOT NULL DEFAULT 'TAXABLE',
    ADD COLUMN IF NOT EXISTS tax_rate_id INT REFERENCES acc_tax_rate_master(tax_rate_id);

UPDATE tbl_item_master
   SET gst_nature = 'TAXABLE'
 WHERE gst_nature IS NULL OR gst_nature NOT IN ('TAXABLE', 'EXEMPT', 'NIL', 'NON_GST');

UPDATE tbl_item_master i
   SET tax_rate_id = NULL
 WHERE i.gst_nature IN ('EXEMPT', 'NIL', 'NON_GST')
   AND i.tax_rate_id IS NOT NULL;

UPDATE tbl_item_master i
   SET tax_rate_id = t.tax_rate_id
  FROM acc_tax_rate_master t
 WHERE i.gst_nature = 'TAXABLE'
   AND i.tax_rate_id IS NULL
   AND t.company_id = i.company_id
   AND t.tax_type_label = 'GST 0%';

ALTER TABLE tbl_item_master
    ALTER COLUMN gst_nature SET DEFAULT 'TAXABLE',
    ALTER COLUMN gst_nature SET NOT NULL,
    ALTER COLUMN tax_rate_id DROP NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_item_gst_nature_tax_rate') THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT ck_item_gst_nature_tax_rate
            CHECK (
                gst_nature IN ('TAXABLE', 'EXEMPT', 'NIL', 'NON_GST')
                AND ((gst_nature = 'TAXABLE' AND tax_rate_id IS NOT NULL)
                     OR (gst_nature <> 'TAXABLE' AND tax_rate_id IS NULL))
            );
    END IF;
END $$;

ALTER TABLE tbl_voucher_item_details
    ADD COLUMN IF NOT EXISTS gst_nature VARCHAR(20);

UPDATE tbl_voucher_item_details d
   SET gst_nature = COALESCE(i.gst_nature, 'TAXABLE')
  FROM tbl_item_master i
 WHERE d.item_id = i.item_id
   AND d.company_id = i.company_id
   AND d.gst_nature IS NULL;

UPDATE tbl_voucher_item_details
   SET gst_nature = 'TAXABLE'
 WHERE gst_nature IS NULL OR gst_nature NOT IN ('TAXABLE', 'EXEMPT', 'NIL', 'NON_GST');

ALTER TABLE tbl_voucher_item_details
    ALTER COLUMN gst_nature SET DEFAULT 'TAXABLE',
    ALTER COLUMN gst_nature SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_voucher_item_gst_nature') THEN
        ALTER TABLE tbl_voucher_item_details
            ADD CONSTRAINT ck_voucher_item_gst_nature
            CHECK (gst_nature IN ('TAXABLE', 'EXEMPT', 'NIL', 'NON_GST'));
    END IF;
END $$;

ALTER TABLE tbl_vehicle_trip
    ADD COLUMN IF NOT EXISTS driver_name VARCHAR(120),
    ADD COLUMN IF NOT EXISTS driver_mobile VARCHAR(30),
    ADD COLUMN IF NOT EXISTS driver_pay_amount NUMERIC(14,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS driver_pay_status VARCHAR(10) NOT NULL DEFAULT 'PAID',
    ADD COLUMN IF NOT EXISTS paid_amount NUMERIC(14,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS balance_due NUMERIC(14,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS payment_status VARCHAR(10) NOT NULL DEFAULT 'PAID';

UPDATE tbl_vehicle_trip
   SET driver_pay_amount = COALESCE(driver_pay_amount, 0),
       driver_pay_status = CASE WHEN driver_pay_status IN ('PAID', 'UNPAID')
                                THEN driver_pay_status ELSE 'PAID' END,
       paid_amount = COALESCE(paid_amount, 0),
       balance_due = COALESCE(balance_due, 0),
       payment_status = CASE WHEN payment_status IN ('PAID', 'PARTIAL', 'UNPAID')
                             THEN payment_status ELSE 'PAID' END;

ALTER TABLE tbl_vehicle_trip
    ALTER COLUMN driver_pay_amount SET DEFAULT 0,
    ALTER COLUMN driver_pay_amount SET NOT NULL,
    ALTER COLUMN driver_pay_status SET DEFAULT 'PAID',
    ALTER COLUMN driver_pay_status SET NOT NULL,
    ALTER COLUMN paid_amount SET DEFAULT 0,
    ALTER COLUMN paid_amount SET NOT NULL,
    ALTER COLUMN balance_due SET DEFAULT 0,
    ALTER COLUMN balance_due SET NOT NULL,
    ALTER COLUMN payment_status SET DEFAULT 'PAID',
    ALTER COLUMN payment_status SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_vehicle_trip_driver_pay_amount') THEN
        ALTER TABLE tbl_vehicle_trip
            ADD CONSTRAINT ck_vehicle_trip_driver_pay_amount CHECK (driver_pay_amount >= 0);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_vehicle_trip_driver_pay_status') THEN
        ALTER TABLE tbl_vehicle_trip
            ADD CONSTRAINT ck_vehicle_trip_driver_pay_status CHECK (driver_pay_status IN ('PAID', 'UNPAID'));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_vehicle_trip_payment_status') THEN
        ALTER TABLE tbl_vehicle_trip
            ADD CONSTRAINT ck_vehicle_trip_payment_status CHECK (payment_status IN ('PAID', 'PARTIAL', 'UNPAID'));
    END IF;
END $$;

ALTER TABLE tbl_vehicle_expense
    ADD COLUMN IF NOT EXISTS payment_mode_id INT,
    ADD COLUMN IF NOT EXISTS bank_account_id INT,
    ADD COLUMN IF NOT EXISTS driver_name VARCHAR(120),
    ADD COLUMN IF NOT EXISTS reference_no VARCHAR(60);

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_vehicle_expense_payment_mode') THEN
        ALTER TABLE tbl_vehicle_expense
            ADD CONSTRAINT fk_vehicle_expense_payment_mode
            FOREIGN KEY (payment_mode_id) REFERENCES tbl_payment_mode(mode_id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_vehicle_expense_bank_account') THEN
        ALTER TABLE tbl_vehicle_expense
            ADD CONSTRAINT fk_vehicle_expense_bank_account
            FOREIGN KEY (bank_account_id) REFERENCES acc_company_bank(account_id);
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_vehicle_trip_payment_status
    ON tbl_vehicle_trip (company_id, payment_status, trip_date);
CREATE INDEX IF NOT EXISTS ix_vehicle_expense_payment_mode
    ON tbl_vehicle_expense (company_id, payment_mode_id);

WITH desired(parent_code, name, endpoint, display_order) AS (
    VALUES
      (10, 'GST Settings', '/Admin/GstConfig/Index', 12),
      (10, 'GST Tax Slabs', '/Admin/TaxRate/Index', 13),
      (100, 'Car Master', '/Fleet/Fleet/Index', 1),
      (100, 'Car Trip & Income', '/Fleet/Fleet/Trips', 2),
      (100, 'Car Expense & Driver Pay', '/Fleet/Fleet/Expenses', 3),
      (100, 'Car Loan Master', '/Loans/Loan/Index', 4),
      (100, 'Car Loan EMI', '/Loans/Loan/EmiList', 5),
      (100, 'Car Profitability', '/Fleet/Fleet/Profitability', 6),
      (100, 'Car Compliance', '/Fleet/Fleet/Compliance', 7),
      (80, 'Customer Udhar - Money to Receive', '/Customer/Udhar/Index', 6)
)
INSERT INTO tbl_manu (menu_name, menu_api_endpoint, manu_code, menu_upper_code, display_order, islock)
SELECT desired.name, desired.endpoint, NULL, desired.parent_code, desired.display_order, FALSE
  FROM desired
 WHERE EXISTS (SELECT 1 FROM tbl_manu p WHERE p.manu_code = desired.parent_code)
   AND NOT EXISTS (
       SELECT 1 FROM tbl_manu existing
        WHERE existing.menu_upper_code = desired.parent_code
          AND (existing.menu_name = desired.name OR existing.menu_api_endpoint = desired.endpoint)
   );

UPDATE tbl_manu m
   SET menu_name = desired.name,
       menu_api_endpoint = desired.endpoint,
       display_order = desired.display_order,
       islock = FALSE
  FROM (VALUES
      (10, 'GST Settings', '/Admin/GstConfig/Index', 12),
      (10, 'GST Tax Slabs', '/Admin/TaxRate/Index', 13),
      (100, 'Car Master', '/Fleet/Fleet/Index', 1),
      (100, 'Car Trip & Income', '/Fleet/Fleet/Trips', 2),
      (100, 'Car Expense & Driver Pay', '/Fleet/Fleet/Expenses', 3),
      (100, 'Car Loan Master', '/Loans/Loan/Index', 4),
      (100, 'Car Loan EMI', '/Loans/Loan/EmiList', 5),
      (100, 'Car Profitability', '/Fleet/Fleet/Profitability', 6),
      (100, 'Car Compliance', '/Fleet/Fleet/Compliance', 7),
      (80, 'Customer Udhar - Money to Receive', '/Customer/Udhar/Index', 6)
  ) AS desired(parent_code, name, endpoint, display_order)
 WHERE m.menu_upper_code = desired.parent_code
   AND (m.menu_name = desired.name OR m.menu_api_endpoint = desired.endpoint);

UPDATE tbl_manu
   SET islock = FALSE
 WHERE manu_code = 100
    OR (menu_upper_code = 100 AND menu_name IN (
        'Car Master', 'Car Trip & Income', 'Car Expense & Driver Pay',
        'Car Loan Master', 'Car Loan EMI', 'Car Profitability', 'Car Compliance'));

INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
SELECT parent_permissions.company_id, parent_permissions.user_id, child.menu_id,
       parent_permissions.can_view
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_menupermission parent_permissions
    ON parent_permissions.menu_id = parent.menu_id
 WHERE child.menu_name IN (
       'GST Settings', 'GST Tax Slabs', 'Car Master', 'Car Trip & Income',
       'Car Expense & Driver Pay', 'Car Loan Master', 'Car Loan EMI',
       'Car Profitability', 'Car Compliance', 'Customer Udhar - Money to Receive')
ON CONFLICT (company_id, user_id, menu_id) DO NOTHING;

INSERT INTO tbl_user_accesstype_master (
    company_id, user_id, menu_id, can_add, can_update, can_delete, can_export, can_approve
)
SELECT parent_permissions.company_id, parent_permissions.user_id, child.menu_id,
       parent_permissions.can_add, parent_permissions.can_update, parent_permissions.can_delete,
       parent_permissions.can_export, parent_permissions.can_approve
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_user_accesstype_master parent_permissions
    ON parent_permissions.menu_id = parent.menu_id
 WHERE child.menu_name IN (
       'GST Settings', 'GST Tax Slabs', 'Car Master', 'Car Trip & Income',
       'Car Expense & Driver Pay', 'Car Loan Master', 'Car Loan EMI',
       'Car Profitability', 'Car Compliance', 'Customer Udhar - Money to Receive')
ON CONFLICT (company_id, user_id, menu_id) DO NOTHING;

INSERT INTO tbl_user_type_menupermission (
    company_id, user_type_id, menu_id, can_view, can_add, can_update,
    can_delete, can_export, can_approve
)
SELECT parent_permissions.company_id, parent_permissions.user_type_id, child.menu_id,
       parent_permissions.can_view, parent_permissions.can_add, parent_permissions.can_update,
       parent_permissions.can_delete, parent_permissions.can_export, parent_permissions.can_approve
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_user_type_menupermission parent_permissions
    ON parent_permissions.menu_id = parent.menu_id
 WHERE child.menu_name IN (
       'GST Settings', 'GST Tax Slabs', 'Car Master', 'Car Trip & Income',
       'Car Expense & Driver Pay', 'Car Loan Master', 'Car Loan EMI',
       'Car Profitability', 'Car Compliance', 'Customer Udhar - Money to Receive')
ON CONFLICT (company_id, user_type_id, menu_id) DO NOTHING;

CREATE OR REPLACE FUNCTION fn_get_user_right(p_company INT, p_user INT, p_menu INT, p_action TEXT) RETURNS BOOLEAN
LANGUAGE sql STABLE AS $$
    WITH access_context AS (
        SELECT u.user_role, m.menu_upper_code, m.islock,
               parent.menu_id IS NOT NULL AND NOT parent.islock AS parent_unlocked,
               mp.can_view AS direct_can_view,
               ua.can_add AS direct_can_add,
               ua.can_update AS direct_can_update,
               ua.can_delete AS direct_can_delete,
               ua.can_export AS direct_can_export,
               ua.can_approve AS direct_can_approve,
               tp.can_view AS type_can_view,
               tp.can_add AS type_can_add,
               tp.can_update AS type_can_update,
               tp.can_delete AS type_can_delete,
               tp.can_export AS type_can_export,
               tp.can_approve AS type_can_approve
          FROM tbl_manu m
          JOIN tbl_user_master u
            ON u.company_id = p_company AND u.user_id = p_user
           AND u.is_active AND NOT u.islock
          LEFT JOIN tbl_manu parent
            ON parent.manu_code = m.menu_upper_code
           AND parent.menu_upper_code = 0
          LEFT JOIN tbl_menupermission mp
            ON mp.company_id = u.company_id AND mp.user_id = u.user_id
           AND mp.menu_id = m.menu_id
          LEFT JOIN tbl_user_accesstype_master ua
            ON ua.company_id = u.company_id AND ua.user_id = u.user_id
           AND ua.menu_id = m.menu_id
          LEFT JOIN tbl_user_type_menupermission tp
            ON tp.company_id = u.company_id AND tp.user_type_id = u.user_type_id
           AND tp.menu_id = m.menu_id
         WHERE m.menu_id = p_menu
    )
    SELECT COALESCE((
        SELECT CASE
                 WHEN islock OR (menu_upper_code <> 0 AND NOT parent_unlocked) THEN FALSE
                 WHEN upper(btrim(user_role)) = 'ADMIN' THEN TRUE
                 WHEN upper(COALESCE(p_action, '')) = 'VIEW'
                   THEN COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE)
                 WHEN upper(COALESCE(p_action, '')) = 'ADD'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_add, FALSE) OR COALESCE(type_can_add, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'UPDATE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_update, FALSE) OR COALESCE(type_can_update, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'DELETE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_delete, FALSE) OR COALESCE(type_can_delete, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'EXPORT'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_export, FALSE) OR COALESCE(type_can_export, FALSE))
                 WHEN upper(COALESCE(p_action, '')) = 'APPROVE'
                   THEN (COALESCE(direct_can_view, FALSE) OR COALESCE(type_can_view, FALSE))
                    AND (COALESCE(direct_can_approve, FALSE) OR COALESCE(type_can_approve, FALSE))
                 ELSE FALSE
               END
          FROM access_context
    ), FALSE)
$$;

-- Reinstall the updated bill and fleet routines against the newly added columns.
\ir 03_procedures.sql

COMMIT;
