-- =====================================================================
-- 31_unlock_all_submenus_with_endpoints.sql
-- Purpose : Owner decision (2026-12-06): every sub-menu row stays visible (islock = FALSE) and must
--           open a working page. Script 20 had locked 24 old endpoint-less rows and script 26 locked
--           the duplicate "Sale Register"; this script gives each of them the endpoint of the page
--           that serves it and unlocks it. A visible row WITHOUT an endpoint crashes the side menu
--           (MenuService: "Menu ... must have a local application endpoint"), so the check section
--           below must be empty.
--           Rows are matched by (parent menu name, row name) - not menu_id - so this also holds on a
--           fresh build. Only rows whose endpoint is NULL/blank get an endpoint; an existing endpoint
--           is never overwritten.
--           Menu rows touched here that have no permission row for a user / user type get a copy of
--           the parent menu's row (same rule as 28; existing rows are never changed).
-- Safe    : ONLY UPDATE tbl_manu + INSERT ... ON CONFLICT DO NOTHING into the permission tables.
--           No DELETE / DROP / TRUNCATE. Re-runnable.
-- Run     : psql, after 26..30.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 31_unlock_all_submenus_with_endpoints.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 31_unlock_all_submenus_with_endpoints.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: the changed rows (old endpoint / lock -> new) are listed in the output; the pre-repair
--           state is in tbl_manu_backup_20261206.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _ep31 (parent_name TEXT, menu_name TEXT, endpoint TEXT) ON COMMIT DROP;
INSERT INTO _ep31 VALUES
    ('Admin',            'Ledger',                    '/Master/Masters/Index?section=ledger'),
    ('Admin',            'Group',                     '/Admin/AccountsGroup/Index'),
    ('Item Master',      'Product',                   '/Item/Product/Index'),
    ('Vendor',           'Add Vendor',                '/Vendor/Party/Index'),
    ('Stocks',           'Stock Journal',             '/Stocks/Stock/Entry'),
    ('Stocks',           'Stock Journal Register',    '/Stocks/Stock/Index'),
    ('Purchase',         'Purchase Voucher',          '/Billing/Bill/Create?billType=PURCHASE'),
    ('Sale',             'Sales Voucher',             '/Billing/Bill/Create?billType=SALE'),
    ('Sale',             'Sale Register',             '/Billing/Bill/Index?billType=SALE'),
    ('Money & Accounts', 'Receipt',                   '/Accounting/Voucher/Create?voucherType=RECEIPT'),
    ('Money & Accounts', 'Payment',                   '/Accounting/Voucher/Create?voucherType=PAYMENT'),
    ('Money & Accounts', 'Bank Deposit Entry',        '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Deposit%20Entry'),
    ('Money & Accounts', 'Bank Withdrawal Entry',     '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry'),
    ('Money & Accounts', 'Journal',                   '/Accounting/Voucher/Create?voucherType=JOURNAL'),
    ('Money & Accounts', 'Trial Balance',             '/Reports/Reports/Index?ReportType=trial-balance'),
    ('Money & Accounts', 'Ledger Report',             '/Reports/Reports/Index?ReportType=ledger'),
    ('Money & Accounts', 'Cash Book',                 '/Reports/Reports/Index?ReportType=cash-book'),
    ('Money & Accounts', 'Bank Book',                 '/Reports/Reports/Index?ReportType=bank-book'),
    ('Money & Accounts', 'Day Book',                  '/Reports/Reports/Index?ReportType=day-book'),
    ('Money & Accounts', 'Profit And Loss',           '/Reports/Reports/Index?ReportType=profit-loss'),
    ('Money & Accounts', 'Balance Sheet',             '/Reports/Reports/Index?ReportType=balance-sheet'),
    ('Car Management',   'Car Trip',                  '/Fleet/Fleet/Trips'),
    ('Car Management',   'Car Expense',               '/Fleet/Fleet/Expenses'),
    ('GST & Reports',    'Partner Investment Report', '/Partner/Partner/Investment'),
    ('HRM',              'Designation Master',        '/Admin/Designation/Index');

CREATE TEMP TABLE _changed31 (menu_id INT, menu_name TEXT, old_ep TEXT, new_ep TEXT,
                              old_lock BOOLEAN) ON COMMIT DROP;

WITH target AS (
    SELECT c.menu_id, c.menu_name, c.menu_api_endpoint AS old_ep, c.islock AS old_lock,
           CASE WHEN c.menu_api_endpoint IS NULL OR btrim(c.menu_api_endpoint) = ''
                THEN e.endpoint ELSE c.menu_api_endpoint END AS new_ep
      FROM tbl_manu c
      JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
      JOIN _ep31 e ON lower(btrim(p.menu_name)) = lower(e.parent_name)
                  AND lower(btrim(c.menu_name)) = lower(e.menu_name)
     WHERE c.manu_code IS NULL
       AND (c.islock OR c.menu_api_endpoint IS NULL OR btrim(c.menu_api_endpoint) = '')),
upd AS (
    UPDATE tbl_manu m
       SET menu_api_endpoint = t.new_ep,
           islock = FALSE
      FROM target t
     WHERE m.menu_id = t.menu_id
    RETURNING m.menu_id, t.menu_name, t.old_ep, t.new_ep, t.old_lock)
INSERT INTO _changed31 SELECT * FROM upd;

-- Unlock the parent section of any row unlocked here (never lock anything).
UPDATE tbl_manu p
   SET islock = FALSE
 WHERE p.menu_upper_code = 0 AND p.manu_code IS NOT NULL AND p.islock
   AND EXISTS (SELECT 1 FROM tbl_manu c JOIN _changed31 x USING (menu_id)
                WHERE c.menu_upper_code = p.manu_code);

-- Permission rows for the touched menus (copy of the parent's row, only where none exists).
INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
SELECT pp.company_id, pp.user_id, c.menu_id, pp.can_view
  FROM _changed31 x
  JOIN tbl_manu c ON c.menu_id = x.menu_id
  JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
  JOIN tbl_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
 WHERE NOT EXISTS (SELECT 1 FROM tbl_menupermission z
                    WHERE z.company_id = pp.company_id AND z.user_id = pp.user_id AND z.menu_id = c.menu_id)
ON CONFLICT DO NOTHING;

INSERT INTO tbl_user_type_menupermission (
    company_id, user_type_id, menu_id, can_view, can_add, can_update, can_delete, can_export, can_approve)
SELECT pp.company_id, pp.user_type_id, c.menu_id,
       pp.can_view, pp.can_add, pp.can_update, pp.can_delete, pp.can_export, pp.can_approve
  FROM _changed31 x
  JOIN tbl_manu c ON c.menu_id = x.menu_id
  JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
  JOIN tbl_user_type_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
 WHERE NOT EXISTS (SELECT 1 FROM tbl_user_type_menupermission z
                    WHERE z.company_id = pp.company_id AND z.user_type_id = pp.user_type_id
                      AND z.menu_id = c.menu_id)
ON CONFLICT DO NOTHING;

\echo
\echo '=== 31 ROWS CHANGED IN THIS RUN ==='
SELECT * FROM _changed31 ORDER BY menu_id;

\echo
\echo '=== 31 CHECK: visible sub-menus without an endpoint (must be empty) ==='
SELECT menu_id, menu_name, menu_upper_code
  FROM tbl_manu
 WHERE manu_code IS NULL AND NOT islock
   AND (menu_api_endpoint IS NULL OR btrim(menu_api_endpoint) = '')
 ORDER BY menu_id;

\echo
\echo '=== 31 INFO: sub-menus still locked ==='
SELECT menu_id, menu_name, menu_api_endpoint
  FROM tbl_manu
 WHERE manu_code IS NULL AND islock
 ORDER BY menu_id;

\if :do_commit
COMMIT;
\echo '>>> 31 COMMITTED'
\else
ROLLBACK;
\echo '>>> 31 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
