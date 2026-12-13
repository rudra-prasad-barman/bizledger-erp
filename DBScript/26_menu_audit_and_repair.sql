-- =====================================================================
-- 26_menu_audit_and_repair.sql
-- Purpose : Restore menu items (tbl_manu) that were locked / had their endpoint set to NULL,
--           add missing pages, fix duplicates, give permissions, and print an audit.
-- Numbering: the number 22 was taken by 22_cash_book_running_balance.sql, so this
--           script is 26 (see FIX_MENU_MESS_FOR_AGENT.txt, Step 1).
-- Safe    : ONLY UPDATE and INSERT. No DELETE / DROP / TRUNCATE. Re-runnable.
--           Takes a backup copy of the 3 menu tables first (tables *_backup_20261206).
-- Run     : psql 13 or newer.
--           1) DRY RUN (shows everything, then ROLLBACK - nothing is saved):
--                psql -h localhost -U <user> -d <db> -f 26_menu_audit_and_repair.sql
--           2) REAL RUN (saves):
--                psql -h localhost -U <user> -d <db> -v do_commit=true -f 26_menu_audit_and_repair.sql
-- Rollback: UPDATE tbl_manu m SET menu_name=b.menu_name, menu_api_endpoint=b.menu_api_endpoint,
--           islock=b.islock FROM tbl_manu_backup_20261206 b WHERE b.menu_id=m.menu_id;
-- Routes  : taken from the controller/action inventory in project_full_details.txt
--           (conventional route {area}/{controller}/{action}). The route probe in
--           FIX_MENU_MESS_FOR_AGENT.txt must confirm every endpoint against the live code.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

-- ---------------------------------------------------------------------
-- 0. SNAPSHOT (kept forever, never overwritten)
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS tbl_manu_backup_20261206 AS TABLE tbl_manu;
CREATE TABLE IF NOT EXISTS tbl_menupermission_backup_20261206 AS TABLE tbl_menupermission;
CREATE TABLE IF NOT EXISTS tbl_user_type_menupermission_backup_20261206 AS TABLE tbl_user_type_menupermission;

CREATE TEMP TABLE _touched (menu_id INT PRIMARY KEY) ON COMMIT DROP;

-- ---------------------------------------------------------------------
-- 1. RESTORE modules that lost their sub-menus (no replacement exists)
--    old_name is checked so a wrong menu_id is never touched.
-- ---------------------------------------------------------------------
CREATE TEMP TABLE _menu_fix (
    menu_id INT, old_name TEXT, new_name TEXT, new_endpoint TEXT
) ON COMMIT DROP;

INSERT INTO _menu_fix (menu_id, old_name, new_name, new_endpoint) VALUES
 (19,'Designation Master',        NULL,                         '/Admin/Admin/Designation'),
 (23,'Password Master',           NULL,                         '/Master/Users/Passwords'),
 (29,'Company Jar Stock',         NULL,                         '/Inventory/Item/JarStock'),
 (30,'Add Partner',               'Add / Manage Partners',      '/Partner/Partner/Index'),
 (31,'Partner ICard Print',       NULL,                         '/Partner/Partner/ICard'),
 (32,'Partner Investment',        NULL,                         '/Partner/Partner/Investment'),
 (33,'Add Distributor',           'Add / Manage Distributors',  '/Distributor/Party/Index'),
 (34,'Distributor ICard Print',   NULL,                         '/Distributor/Party/ICard'),
 (66,'Department Master',         NULL,                         '/HRM/Hrm/Department'),
 (68,'Employee Registration',     NULL,                         '/HRM/Hrm/Employee'),
 (69,'Employee Salary',           NULL,                         '/HRM/Hrm/Salary'),
 (70,'In Out Time',               NULL,                         '/HRM/Hrm/Punches'),
 (71,'Salary Generate',           NULL,                         '/HRM/Hrm/Generate'),
 (72,'Salary Payment',            NULL,                         '/HRM/Hrm/Payments'),
 (73,'Attendance',                NULL,                         '/HRM/Hrm/Attendance');

WITH u AS (
    UPDATE tbl_manu m
       SET menu_api_endpoint = f.new_endpoint,
           menu_name         = COALESCE(f.new_name, m.menu_name),
           islock            = FALSE
      FROM _menu_fix f
     WHERE m.menu_id = f.menu_id
       AND m.menu_name = f.old_name
       AND (m.islock OR m.menu_api_endpoint IS NULL)
 RETURNING m.menu_id)
INSERT INTO _touched SELECT menu_id FROM u ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------
-- 2. ADD pages that exist in the project but have NO menu item
--    (children only: manu_code NULL, menu_upper_code = parent's manu_code)
-- ---------------------------------------------------------------------
CREATE TEMP TABLE _new_menu (
    menu_name TEXT, endpoint TEXT, parent_code INT, ord INT
) ON COMMIT DROP;

INSERT INTO _new_menu (menu_name, endpoint, parent_code, ord) VALUES
 ('Voucher Register',        '/Accounting/Voucher/Index',      90, 13),
 ('Audit Log',               '/Audit/Audit/Index',             10, 14),
 ('Backup',                  '/Master/Backup/Index',           10, 15),
 ('User Type Permissions',   '/Master/Users/TypePermissions',  10, 16),
 ('Loan Outstanding',        '/Loans/Loan/Outstanding',       100,  8);

WITH ins AS (
    INSERT INTO tbl_manu (menu_name, menu_api_endpoint, menu_upper_code, display_order, islock)
    SELECT n.menu_name, n.endpoint, n.parent_code, n.ord, FALSE
      FROM _new_menu n
     WHERE EXISTS (SELECT 1 FROM tbl_manu p
                    WHERE p.manu_code = n.parent_code AND p.menu_upper_code = 0)
       AND NOT EXISTS (SELECT 1 FROM tbl_manu x
                        WHERE lower(split_part(x.menu_api_endpoint,'?',1))
                            = lower(split_part(n.endpoint,'?',1)))
 RETURNING menu_id)
INSERT INTO _touched SELECT menu_id FROM ins ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------
-- 3. DUPLICATES: two unlocked rows, same parent, same endpoint -> keep the older id,
--    lock the newer one (reversible; nothing deleted).
-- ---------------------------------------------------------------------
UPDATE tbl_manu m
   SET islock = TRUE
 WHERE m.islock = FALSE
   AND m.menu_api_endpoint IS NOT NULL
   AND EXISTS (SELECT 1 FROM tbl_manu k
                WHERE k.menu_id < m.menu_id
                  AND k.islock = FALSE
                  AND k.menu_upper_code = m.menu_upper_code
                  AND lower(k.menu_api_endpoint) = lower(m.menu_api_endpoint));

-- ---------------------------------------------------------------------
-- 4. PERMISSIONS: every restored / new menu gets the same access as its parent menu
--    (only for users / user types that already have the parent). Existing rows are kept.
--    Columns are read from the real tables, so it works with your exact permission columns.
-- ---------------------------------------------------------------------
DO $$
DECLARE
    t    TEXT;
    cols TEXT;
    r    RECORD;
BEGIN
    FOREACH t IN ARRAY ARRAY['tbl_menupermission','tbl_user_type_menupermission'] LOOP
        SELECT string_agg(quote_ident(column_name), ', ' ORDER BY ordinal_position)
          INTO cols
          FROM information_schema.columns
         WHERE table_schema = 'public'
           AND table_name   = t
           AND column_name <> 'menu_id'
           AND is_identity  = 'NO'
           AND COALESCE(is_generated,'NEVER') = 'NEVER';

        FOR r IN
            SELECT c.menu_id AS child_id, p.menu_id AS parent_id
              FROM _touched x
              JOIN tbl_manu c ON c.menu_id = x.menu_id
              JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
        LOOP
            EXECUTE format(
              'INSERT INTO %I (menu_id, %s) SELECT %s, %s FROM %I WHERE menu_id = %s ON CONFLICT DO NOTHING',
              t, cols, r.child_id, cols, t, r.parent_id);
        END LOOP;
    END LOOP;
END $$;

-- =====================================================================
-- 5. AUDIT REPORT (read-only). Anything listed here still needs attention.
-- =====================================================================
\echo
\echo '=== CHANGES MADE IN THIS RUN (restored or added menu rows) ==='
SELECT m.menu_id, m.menu_name, m.menu_api_endpoint, m.menu_upper_code AS parent_code, m.islock
  FROM tbl_manu m JOIN _touched t USING (menu_id)
 ORDER BY m.menu_upper_code, m.display_order, m.menu_id;

-- Old rows that were intentionally replaced by a new row (locking them is correct)
CREATE TEMP TABLE _replaced_by (old_id INT, new_id INT) ON COMMIT DROP;
INSERT INTO _replaced_by VALUES
 (21,140),(22,124),(26,138),(35,114),(37,115),(38,137),(39,113),(41,117),(43,123),(44,122),
 (45,129),(46,118),(47,126),(48,116),(49,131),(50,128),(51,125),(52,139),(53,109),(54,119),
 (56,149),(57,148),(65,32),(67,19),(132,42);

\echo
\echo '=== A. LOCKED or ENDPOINT-LESS child rows with NO replacement (must be empty) ==='
SELECT m.menu_id, m.menu_name, m.menu_api_endpoint, m.islock
  FROM tbl_manu m
 WHERE m.menu_upper_code > 0
   AND (m.islock OR m.menu_api_endpoint IS NULL)
   AND m.menu_id NOT IN (SELECT old_id FROM _replaced_by)
 ORDER BY m.menu_upper_code, m.menu_id;

\echo
\echo '=== B. PARENT menus that would open an EMPTY section (must be empty) ==='
SELECT p.menu_id, p.menu_name
  FROM tbl_manu p
 WHERE p.menu_upper_code = 0 AND NOT p.islock AND p.menu_api_endpoint IS NULL
   AND NOT EXISTS (SELECT 1 FROM tbl_manu c
                    WHERE c.menu_upper_code = p.manu_code AND NOT c.islock
                      AND c.menu_api_endpoint IS NOT NULL);

\echo
\echo '=== C. DUPLICATE endpoints still visible (must be empty) ==='
SELECT lower(menu_api_endpoint) AS endpoint, count(*) AS rows, string_agg(menu_name, ' | ') AS names
  FROM tbl_manu
 WHERE NOT islock AND menu_api_endpoint IS NOT NULL
 GROUP BY 1 HAVING count(*) > 1;

\echo
\echo '=== D. CHILD rows whose parent does not exist (must be empty) ==='
SELECT c.menu_id, c.menu_name, c.menu_upper_code
  FROM tbl_manu c
 WHERE c.menu_upper_code > 0
   AND NOT EXISTS (SELECT 1 FROM tbl_manu p WHERE p.manu_code = c.menu_upper_code);

\echo
\echo '=== E. VISIBLE rows with no endpoint (dead links; parents with children are fine) ==='
SELECT m.menu_id, m.menu_name
  FROM tbl_manu m
 WHERE NOT m.islock AND m.menu_api_endpoint IS NULL
   AND NOT EXISTS (SELECT 1 FROM tbl_manu c WHERE c.menu_upper_code = m.manu_code);

\echo
\echo '=== F. USER TYPES that cannot see a visible menu (check whether this is intended) ==='
SELECT ut.user_type_id, m.menu_id, m.menu_name
  FROM tbl_user_type_master ut
  CROSS JOIN tbl_manu m
 WHERE NOT m.islock AND m.menu_api_endpoint IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM tbl_user_type_menupermission x
                    WHERE x.company_id = ut.company_id AND x.user_type_id = ut.user_type_id
                      AND x.menu_id = m.menu_id AND x.can_view)
 ORDER BY ut.user_type_id, m.menu_id;

-- ---------------------------------------------------------------------
-- G. PROJECT SCOPE CHECK: every user-facing page in the project vs the menu
--    (match is by name token in the endpoint; "NO" = no menu item points to this page).
--    Final judge is the route probe, because legacy routes like /Item/Unit/Index are rewritten.
-- ---------------------------------------------------------------------
CREATE TEMP TABLE _scope (module TEXT, page TEXT, pattern TEXT) ON COMMIT DROP;
INSERT INTO _scope VALUES
 ('Accounting','Voucher Register','Voucher/Index'),
 ('Accounting','Voucher entry (Receipt/Payment/Contra/Journal)','Voucher/Create'),
 ('Accounting','Quick Expense','QuickExpense'),
 ('Accounting','Quick Income','QuickIncome'),
 ('Accounting','Bank Reconciliation','BankReconciliation'),
 ('Admin','Branch Master','Branch'),
 ('Admin','User Type Master','UserType'),
 ('Admin','Designation Master','Designation'),
 ('Admin','Account Groups','AccountsGroup'),
 ('Admin','Voucher Numbering','CodeSequence'),
 ('Admin','Financial Year','FinancialYear'),
 ('Admin','GST Settings','GstConfig'),
 ('Admin','GST Tax Slabs','TaxRate'),
 ('Admin','Portfolio','Portfolio'),
 ('Audit','Audit Log','/Audit/'),
 ('Billing','Sale Bill','billType=SALE($|&)'),
 ('Billing','Purchase Bill','billType=PURCHASE($|&)'),
 ('Billing','Sale Return (Credit Note)','SALE_RETURN'),
 ('Billing','Purchase Return (Debit Note)','PURCHASE_RETURN'),
 ('Customer','Customers','Customer/Party|Parties/Party'),
 ('Customer','Customer Udhar','Customer/Udhar'),
 ('Vendor','Vendors','Vendor/Party'),
 ('Vendor','Vendor Udhar','Vendor/Udhar'),
 ('Distributor','Distributors','Distributor/Party/Index'),
 ('Distributor','Distributor ICard','Distributor/Party/ICard'),
 ('Partner','Partners','Partner/Partner/Index'),
 ('Partner','Partner ICard','Partner/Partner/ICard'),
 ('Partner','Partner Investment','Partner/Partner/Investment'),
 ('Fleet','Car Master','Fleet/Fleet/Index'),
 ('Fleet','Car Trips','Fleet/Fleet/Trips'),
 ('Fleet','Car Expenses','Fleet/Fleet/Expenses'),
 ('Fleet','Car Profitability','Fleet/Fleet/Profitability'),
 ('Fleet','Car Compliance','Fleet/Fleet/Compliance'),
 ('Loans','Loan Master','Loan/Index'),
 ('Loans','Loan EMI list','Loan/EmiList'),
 ('Loans','Loan Outstanding','Loan/Outstanding'),
 ('HRM','Department','Hrm/Department'),
 ('HRM','Employee','Hrm/Employee'),
 ('HRM','Employee Salary','Hrm/Salary'),
 ('HRM','In/Out Time','Hrm/Punches'),
 ('HRM','Attendance','Hrm/Attendance'),
 ('HRM','Salary Generate','Hrm/Generate'),
 ('HRM','Salary Payment','Hrm/Payments'),
 ('Inventory','Units','/Unit/'),
 ('Inventory','Category','/Category/'),
 ('Inventory','SubCategory','/SubCategory/'),
 ('Inventory','Products','/Product/'),
 ('Inventory','Raw Materials','/RawMaterial/'),
 ('Inventory','Bill of Materials','ProductRawMaterial'),
 ('Inventory','Jar Stock','JarStock'),
 ('Stocks','Stock Entry / Adjustment','Stocks/Stock/Entry'),
 ('Stocks','Stock Register','Stocks/Stock/Index'),
 ('Master','Company Info','Company/Setup'),
 ('Master','Branding','Branding'),
 ('Master','Users','Users/Index'),
 ('Master','Menu Permission','MenuPermissions'),
 ('Master','User Type Permissions','TypePermissions'),
 ('Master','Password Master','Users/Passwords'),
 ('Master','Backup','Backup'),
 ('Master','Ledgers','section=ledger'),
 ('Master','Bank Accounts','section=bank'),
 ('Expenses','Expenses','Expenses/Expense'),
 ('Reports','Profit & Loss','ReportType=profit-loss'),
 ('Reports','Trial Balance','ReportType=trial-balance'),
 ('Reports','Balance Sheet','ReportType=balance-sheet'),
 ('Reports','Day Book','ReportType=day-book'),
 ('Reports','Cash Book','ReportType=cash-book'),
 ('Reports','Bank Book','ReportType=bank-book'),
 ('Reports','Ledger Report','ReportType=ledger'),
 ('Reports','GSTR-1','GSTR1|Gstr1'),
 ('Reports','GSTR-2','GSTR2|Gstr2'),
 ('Reports','GSTR-3B','GSTR3B|Gstr3b'),
 ('Reports','Stock Availability','StockAvailability'),
 ('Reports','Sale Entry Report','SaleRegister'),
 ('Reports','Sales Daily','SalesDaily');

\echo
\echo '=== G. SCOPE CHECK: pages with NO visible menu item (investigate each) ==='
SELECT s.module, s.page
  FROM _scope s
 WHERE NOT EXISTS (SELECT 1 FROM tbl_manu m
                    WHERE NOT m.islock AND m.menu_api_endpoint ~* s.pattern)
 ORDER BY s.module, s.page;

\echo
\echo '=== FINAL: visible menu tree ==='
SELECT p.display_order AS p_order, p.menu_name AS section,
       c.display_order AS c_order, c.menu_name AS item, c.menu_api_endpoint
  FROM tbl_manu p
  LEFT JOIN tbl_manu c ON c.menu_upper_code = p.manu_code AND NOT c.islock
 WHERE p.menu_upper_code = 0 AND NOT p.islock
 ORDER BY p.display_order, c.display_order, c.menu_id;

-- ---------------------------------------------------------------------
-- Save only when run with -v do_commit=true
-- ---------------------------------------------------------------------
\if :do_commit
COMMIT;
\echo '>>> COMMITTED'
\else
ROLLBACK;
\echo '>>> DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
