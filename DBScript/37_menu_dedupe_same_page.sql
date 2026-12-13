-- =====================================================================
-- 37_menu_dedupe_same_page.sql
-- Purpose : Owner request (2026-12-08): the side menu showed the same page twice under different
--           names (e.g. "Receipt" and "Money Received", "Product" and "Product Master", reports
--           listed in both Money & Accounts and GST & Reports). This replaces the 2026-12-06
--           "keep every sub-menu visible" decision of script 31 for these duplicate pairs only.
--           For each pair one row stays visible (KEEP) and the other is hidden (islock = TRUE).
--           Nothing is deleted: the hidden row, its endpoint and its permission rows all stay.
--           Before hiding, every user / user type that had access through the hidden row gets the
--           same access on the kept row (flags are OR-ed, never reduced), so nobody loses a page.
--           The app (MenuAccessFilter.LegacyMenuNames) maps each hidden name to the kept name.
--           Rows are matched by (parent menu name, row name) - not menu_id - so this also holds on
--           a fresh build. A pair is skipped when its kept row is missing or hidden.
-- Safe    : ONLY UPDATE tbl_manu.islock + INSERT ... ON CONFLICT DO UPDATE (OR of flags) on the
--           permission tables. No DELETE / DROP / TRUNCATE. Re-runnable.
-- Run     : psql, after 31.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 37_menu_dedupe_same_page.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 37_menu_dedupe_same_page.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: the hidden rows are listed in the output; to show one again:
--           UPDATE tbl_manu SET islock = FALSE WHERE menu_id = <id>;
--           (the merged permission rows on the kept menus are harmless to keep).
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _pair37 (hide_parent TEXT, hide_name TEXT, keep_parent TEXT, keep_name TEXT) ON COMMIT DROP;
INSERT INTO _pair37 VALUES
    ('HRM',              'Designation Master',            'Admin',            'Designation Master'),
    ('Admin',            'Ledgers',                       'Admin',            'Ledger'),
    ('Admin',            'Group',                         'Admin',            'Account Groups'),
    ('Item Master',      'Product',                       'Item Master',      'Product Master'),
    ('GST & Reports',    'Partner Investment Report',     'Partner',          'Partner Investment'),
    ('Vendor',           'Add Vendor',                    'Vendor',           'Add / Manage Vendors'),
    ('Stocks',           'Stock Adjustment / Opening',    'Stocks',           'Stock Journal'),
    ('Stocks',           'Stock Register',                'Stocks',           'Stock Journal Register'),
    ('Purchase',         'Purchase Voucher',              'Purchase',         'New Purchase Bill'),
    ('Sale',             'Sales Voucher',                 'Sale',             'New Sale Bill'),
    ('Sale',             'Sale Register',                 'Sale',             'Sales Register'),
    ('Money & Accounts', 'Money Received',                'Money & Accounts', 'Receipt'),
    ('Money & Accounts', 'Money Paid',                    'Money & Accounts', 'Payment'),
    ('Money & Accounts', 'Bank Deposit (Cash to Bank)',   'Money & Accounts', 'Bank Deposit Entry'),
    ('Money & Accounts', 'Bank Withdrawal (Bank to Cash)','Money & Accounts', 'Bank Withdrawal Entry'),
    ('Money & Accounts', 'Adjustment Entry',              'Money & Accounts', 'Journal'),
    ('Money & Accounts', 'Trial Balance',                 'GST & Reports',    'Trial Balance'),
    ('Money & Accounts', 'Ledger Report',                 'GST & Reports',    'Ledger Report'),
    ('Money & Accounts', 'Cash Book',                     'GST & Reports',    'Cash Book'),
    ('Money & Accounts', 'Bank Book',                     'GST & Reports',    'Bank Book'),
    ('Money & Accounts', 'Day Book',                      'GST & Reports',    'Day Book'),
    ('Money & Accounts', 'Profit And Loss',               'GST & Reports',    'Profit & Loss'),
    ('Money & Accounts', 'Balance Sheet',                 'GST & Reports',    'Balance Sheet'),
    ('Car Management',   'Car Trip',                      'Car Management',   'Car Trip & Income'),
    ('Car Management',   'Car Expense',                   'Car Management',   'Car Expense & Driver Pay');

-- Resolve the pairs to menu_ids (sub-menu rows under a main menu only).
CREATE TEMP TABLE _map37 (hide_id INT, hide_label TEXT, keep_id INT, keep_label TEXT, was_locked BOOLEAN) ON COMMIT DROP;
INSERT INTO _map37
SELECT h.menu_id, hp.menu_name || ' > ' || h.menu_name,
       k.menu_id, kp.menu_name || ' > ' || k.menu_name, h.islock
  FROM _pair37 x
  JOIN tbl_manu hp ON hp.menu_upper_code = 0 AND lower(btrim(hp.menu_name)) = lower(x.hide_parent)
  JOIN tbl_manu h  ON h.menu_upper_code = hp.manu_code AND h.manu_code IS NULL
                  AND lower(btrim(h.menu_name)) = lower(x.hide_name)
  JOIN tbl_manu kp ON kp.menu_upper_code = 0 AND lower(btrim(kp.menu_name)) = lower(x.keep_parent)
  JOIN tbl_manu k  ON k.menu_upper_code = kp.manu_code AND k.manu_code IS NULL
                  AND lower(btrim(k.menu_name)) = lower(x.keep_name)
 WHERE NOT k.islock
   AND h.menu_id <> k.menu_id;

-- 1) Carry access from the hidden row onto the kept row (OR of flags; never reduces access).
INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
SELECT p.company_id, p.user_id, m.keep_id, bool_or(p.can_view)
  FROM _map37 m
  JOIN tbl_menupermission p ON p.menu_id = m.hide_id
 GROUP BY p.company_id, p.user_id, m.keep_id
ON CONFLICT (company_id, user_id, menu_id) DO UPDATE
   SET can_view = tbl_menupermission.can_view OR EXCLUDED.can_view
 WHERE EXCLUDED.can_view AND NOT tbl_menupermission.can_view;

INSERT INTO tbl_user_accesstype_master (company_id, user_id, menu_id,
       can_add, can_update, can_delete, can_export, can_approve)
SELECT a.company_id, a.user_id, m.keep_id,
       bool_or(a.can_add), bool_or(a.can_update), bool_or(a.can_delete),
       bool_or(a.can_export), bool_or(a.can_approve)
  FROM _map37 m
  JOIN tbl_user_accesstype_master a ON a.menu_id = m.hide_id
 GROUP BY a.company_id, a.user_id, m.keep_id
ON CONFLICT (company_id, user_id, menu_id) DO UPDATE
   SET can_add     = tbl_user_accesstype_master.can_add     OR EXCLUDED.can_add,
       can_update  = tbl_user_accesstype_master.can_update  OR EXCLUDED.can_update,
       can_delete  = tbl_user_accesstype_master.can_delete  OR EXCLUDED.can_delete,
       can_export  = tbl_user_accesstype_master.can_export  OR EXCLUDED.can_export,
       can_approve = tbl_user_accesstype_master.can_approve OR EXCLUDED.can_approve
 WHERE (EXCLUDED.can_add     AND NOT tbl_user_accesstype_master.can_add)
    OR (EXCLUDED.can_update  AND NOT tbl_user_accesstype_master.can_update)
    OR (EXCLUDED.can_delete  AND NOT tbl_user_accesstype_master.can_delete)
    OR (EXCLUDED.can_export  AND NOT tbl_user_accesstype_master.can_export)
    OR (EXCLUDED.can_approve AND NOT tbl_user_accesstype_master.can_approve);

INSERT INTO tbl_user_type_menupermission (company_id, user_type_id, menu_id,
       can_view, can_add, can_update, can_delete, can_export, can_approve)
SELECT t.company_id, t.user_type_id, m.keep_id,
       bool_or(t.can_view), bool_or(t.can_add), bool_or(t.can_update), bool_or(t.can_delete),
       bool_or(t.can_export), bool_or(t.can_approve)
  FROM _map37 m
  JOIN tbl_user_type_menupermission t ON t.menu_id = m.hide_id
 GROUP BY t.company_id, t.user_type_id, m.keep_id
ON CONFLICT (company_id, user_type_id, menu_id) DO UPDATE
   SET can_view    = tbl_user_type_menupermission.can_view    OR EXCLUDED.can_view,
       can_add     = tbl_user_type_menupermission.can_add     OR EXCLUDED.can_add,
       can_update  = tbl_user_type_menupermission.can_update  OR EXCLUDED.can_update,
       can_delete  = tbl_user_type_menupermission.can_delete  OR EXCLUDED.can_delete,
       can_export  = tbl_user_type_menupermission.can_export  OR EXCLUDED.can_export,
       can_approve = tbl_user_type_menupermission.can_approve OR EXCLUDED.can_approve
 WHERE (EXCLUDED.can_view    AND NOT tbl_user_type_menupermission.can_view)
    OR (EXCLUDED.can_add     AND NOT tbl_user_type_menupermission.can_add)
    OR (EXCLUDED.can_update  AND NOT tbl_user_type_menupermission.can_update)
    OR (EXCLUDED.can_delete  AND NOT tbl_user_type_menupermission.can_delete)
    OR (EXCLUDED.can_export  AND NOT tbl_user_type_menupermission.can_export)
    OR (EXCLUDED.can_approve AND NOT tbl_user_type_menupermission.can_approve);

-- 2) Hide the duplicate rows.
UPDATE tbl_manu t
   SET islock = TRUE
  FROM _map37 m
 WHERE t.menu_id = m.hide_id AND NOT t.islock;

\echo
\echo '=== 37 DUPLICATE ROWS (hidden -> kept) ==='
SELECT hide_id, hide_label, keep_id, keep_label,
       CASE WHEN was_locked THEN 'already hidden' ELSE 'hidden now' END AS status
  FROM _map37 ORDER BY hide_id;

\echo
\echo '=== 37 INFO: pairs skipped (a row is missing, or the kept row is hidden) ==='
SELECT x.* FROM _pair37 x
 WHERE NOT EXISTS (SELECT 1 FROM _map37 m
                    WHERE m.hide_label = x.hide_parent || ' > ' || x.hide_name);

\echo
\echo '=== 37 CHECK: one page still listed twice in the visible menu (must be empty) ==='
SELECT c.menu_api_endpoint, string_agg(c.menu_id || ' ' || c.menu_name, ', ' ORDER BY c.menu_id) AS rows
  FROM tbl_manu c
  JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0 AND NOT p.islock
 WHERE c.manu_code IS NULL AND NOT c.islock
   AND c.menu_api_endpoint IS NOT NULL AND btrim(c.menu_api_endpoint) <> ''
 GROUP BY c.menu_api_endpoint
HAVING count(*) > 1;

\if :do_commit
COMMIT;
\echo '>>> 37 COMMITTED'
\else
ROLLBACK;
\echo '>>> 37 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
