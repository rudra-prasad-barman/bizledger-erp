-- =====================================================================
-- 27_menu_repair_fresh_build.sql
-- Purpose : Make the menu repair of 26_menu_audit_and_repair.sql hold on a FRESH database too.
--           26 matches rows by menu_id; on a fresh build (FULL_DATABASE_BUILD.sql) the menu_ids
--           differ from the live database (from Portfolio onwards), so Company Jar Stock,
--           Partner and Distributor rows were not restored there. 08_schema_restructure.sql also
--           locks the Partner / Distributor / HRM parent menus (manu_code 30, 40, 120), which the
--           live database later unlocked by hand.
--           This script repeats the restore by (parent manu_code, menu_name), unlocks those three
--           parents, copies parent permissions to rows it touched, and prints a NAME-based audit.
-- Safe    : ONLY UPDATE and INSERT. No DELETE / DROP / TRUNCATE. Re-runnable.
--           On the live database (already repaired by 26) it changes nothing.
-- Run     : psql 13 or newer, after 26.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 27_menu_repair_fresh_build.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 27_menu_repair_fresh_build.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for 26 and 27.
-- Rollback: UPDATE tbl_manu m SET menu_name=b.menu_name, menu_api_endpoint=b.menu_api_endpoint,
--           islock=b.islock FROM tbl_manu_backup_20261206 b WHERE b.menu_id=m.menu_id;
--           (snapshot taken by 26; on a fresh build it is the state after 25)
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _touched27 (menu_id INT PRIMARY KEY) ON COMMIT DROP;

-- ---------------------------------------------------------------------
-- 1. RESTORE child rows by parent + name (same list as 26 step 1)
-- ---------------------------------------------------------------------
CREATE TEMP TABLE _menu_fix27 (
    parent_code INT, old_name TEXT, new_name TEXT, new_endpoint TEXT
) ON COMMIT DROP;

INSERT INTO _menu_fix27 (parent_code, old_name, new_name, new_endpoint) VALUES
 ( 10,'Designation Master',        NULL,                         '/Admin/Admin/Designation'),
 ( 10,'Password Master',           NULL,                         '/Master/Users/Passwords'),
 ( 20,'Company Jar Stock',         NULL,                         '/Inventory/Item/JarStock'),
 ( 30,'Add Partner',               'Add / Manage Partners',      '/Partner/Partner/Index'),
 ( 30,'Partner ICard Print',       NULL,                         '/Partner/Partner/ICard'),
 ( 30,'Partner Investment',        NULL,                         '/Partner/Partner/Investment'),
 ( 40,'Add Distributor',           'Add / Manage Distributors',  '/Distributor/Party/Index'),
 ( 40,'Distributor ICard Print',   NULL,                         '/Distributor/Party/ICard'),
 (120,'Department Master',         NULL,                         '/HRM/Hrm/Department'),
 (120,'Employee Registration',     NULL,                         '/HRM/Hrm/Employee'),
 (120,'Employee Salary',           NULL,                         '/HRM/Hrm/Salary'),
 (120,'In Out Time',               NULL,                         '/HRM/Hrm/Punches'),
 (120,'Salary Generate',           NULL,                         '/HRM/Hrm/Generate'),
 (120,'Salary Payment',            NULL,                         '/HRM/Hrm/Payments'),
 (120,'Attendance',                NULL,                         '/HRM/Hrm/Attendance');

WITH u AS (
    UPDATE tbl_manu m
       SET menu_api_endpoint = f.new_endpoint,
           menu_name         = COALESCE(f.new_name, m.menu_name),
           islock            = FALSE
      FROM _menu_fix27 f
     WHERE m.manu_code IS NULL
       AND m.menu_upper_code = f.parent_code
       AND m.menu_name = f.old_name
       AND (m.islock OR m.menu_api_endpoint IS NULL)
       -- never create a second visible row for the same page
       AND NOT EXISTS (SELECT 1 FROM tbl_manu x
                        WHERE x.menu_id <> m.menu_id AND NOT x.islock
                          AND lower(split_part(x.menu_api_endpoint,'?',1)) = lower(f.new_endpoint))
 RETURNING m.menu_id)
INSERT INTO _touched27 SELECT menu_id FROM u ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------
-- 2. UNLOCK parents Partner / Distributor / HRM when they now have visible children
-- ---------------------------------------------------------------------
WITH u AS (
    UPDATE tbl_manu p
       SET islock = FALSE
     WHERE p.menu_upper_code = 0
       AND p.islock
       AND (p.manu_code, p.menu_name) IN ((30,'Partner'),(40,'Distributor'),(120,'HRM'))
       AND EXISTS (SELECT 1 FROM tbl_manu c
                    WHERE c.menu_upper_code = p.manu_code AND NOT c.islock
                      AND c.menu_api_endpoint IS NOT NULL)
 RETURNING p.menu_id)
INSERT INTO _touched27 SELECT menu_id FROM u ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------
-- 3. PERMISSIONS: restored child rows get the same access as their parent menu
--    (only for users / user types that already have the parent). Existing rows are kept.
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
              FROM _touched27 x
              JOIN tbl_manu c ON c.menu_id = x.menu_id AND c.manu_code IS NULL
              JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
        LOOP
            EXECUTE format(
              'INSERT INTO %I (menu_id, %s) SELECT %s, %s FROM %I WHERE menu_id = %s ON CONFLICT DO NOTHING',
              t, cols, r.child_id, cols, t, r.parent_id);
        END LOOP;
    END LOOP;
END $$;

-- =====================================================================
-- 4. AUDIT REPORT (read-only, NAME-based so it is valid on any database)
-- =====================================================================
\echo
\echo '=== 27 CHANGES MADE IN THIS RUN ==='
SELECT m.menu_id, m.menu_name, m.menu_api_endpoint, m.menu_upper_code AS parent_code, m.islock
  FROM tbl_manu m JOIN _touched27 t USING (menu_id)
 ORDER BY m.menu_upper_code, m.display_order, m.menu_id;

-- Legacy rows intentionally replaced by a newer row (same pairs as 26, by parent + name)
CREATE TEMP TABLE _replaced27 (
    old_parent INT, old_name TEXT, new_parent INT, new_name TEXT
) ON COMMIT DROP;
INSERT INTO _replaced27 VALUES
 ( 10,'Ledger',                 10,'Ledgers'),
 ( 10,'Group',                  10,'Account Groups'),
 ( 20,'Product',                20,'Product Master'),
 ( 50,'Add Vendor',             50,'Add / Manage Vendors'),
 ( 60,'Stock Journal',          60,'Stock Adjustment / Opening'),
 ( 60,'Stock Journal Register', 60,'Stock Register'),
 ( 70,'Purchase Voucher',       70,'New Purchase Bill'),
 ( 80,'Sales Voucher',          80,'New Sale Bill'),
 ( 80,'Sale Register',          80,'Sales Register'),
 ( 90,'Receipt',                90,'Money Received'),
 ( 90,'Payment',                90,'Money Paid'),
 ( 90,'Bank Deposit Entry',     90,'Bank Deposit (Cash to Bank)'),
 ( 90,'Bank Withdrawal Entry',  90,'Bank Withdrawal (Bank to Cash)'),
 ( 90,'Journal',                90,'Adjustment Entry'),
 ( 90,'Trial Balance',         110,'Trial Balance'),
 ( 90,'Ledger Report',         110,'Ledger Report'),
 ( 90,'Cash Book',             110,'Cash Book'),
 ( 90,'Bank Book',             110,'Bank Book'),
 ( 90,'Day Book',              110,'Day Book'),
 ( 90,'Profit And Loss',       110,'Profit & Loss'),
 ( 90,'Balance Sheet',         110,'Balance Sheet'),
 (100,'Car Trip',              100,'Car Trip & Income'),
 (100,'Car Expense',           100,'Car Expense & Driver Pay'),
 (110,'Partner Investment Report', 30,'Partner Investment'),
 (120,'Designation Master',     10,'Designation Master');

\echo
\echo '=== 27-A. LOCKED or ENDPOINT-LESS child rows with NO replacement (must be empty) ==='
SELECT m.menu_id, m.menu_upper_code AS parent_code, m.menu_name, m.menu_api_endpoint, m.islock
  FROM tbl_manu m
 WHERE m.manu_code IS NULL
   AND (m.islock OR m.menu_api_endpoint IS NULL)
   AND NOT EXISTS (SELECT 1 FROM _replaced27 r
                    WHERE r.old_parent = m.menu_upper_code AND r.old_name = m.menu_name)
 ORDER BY m.menu_upper_code, m.menu_id;

\echo
\echo '=== 27-A2. REPLACEMENT rows that are missing or hidden (must be empty) ==='
SELECT r.old_name, r.new_parent, r.new_name
  FROM _replaced27 r
 WHERE NOT EXISTS (SELECT 1 FROM tbl_manu n
                    WHERE n.menu_upper_code = r.new_parent AND n.menu_name = r.new_name
                      AND NOT n.islock AND n.menu_api_endpoint IS NOT NULL);

\echo
\echo '=== 27-B. PARENT menus that would open an EMPTY section (must be empty) ==='
SELECT p.menu_id, p.menu_name
  FROM tbl_manu p
 WHERE p.menu_upper_code = 0 AND NOT p.islock AND p.menu_api_endpoint IS NULL
   AND NOT EXISTS (SELECT 1 FROM tbl_manu c
                    WHERE c.menu_upper_code = p.manu_code AND NOT c.islock
                      AND c.menu_api_endpoint IS NOT NULL);

\echo
\echo '=== 27-B2. LOCKED parents hiding visible children (must be empty) ==='
SELECT p.menu_id, p.menu_name, count(c.menu_id) AS hidden_children
  FROM tbl_manu p
  JOIN tbl_manu c ON c.menu_upper_code = p.manu_code AND NOT c.islock
                 AND c.menu_api_endpoint IS NOT NULL
 WHERE p.menu_upper_code = 0 AND p.islock
 GROUP BY p.menu_id, p.menu_name;

\echo
\echo '=== 27-C. DUPLICATE endpoints still visible (must be empty) ==='
SELECT lower(menu_api_endpoint) AS endpoint, count(*) AS rows, string_agg(menu_name, ' | ') AS names
  FROM tbl_manu
 WHERE NOT islock AND menu_api_endpoint IS NOT NULL
 GROUP BY 1 HAVING count(*) > 1;

\echo
\echo '=== 27-D. CHILD rows whose parent does not exist (must be empty) ==='
SELECT c.menu_id, c.menu_name, c.menu_upper_code
  FROM tbl_manu c
 WHERE c.menu_upper_code > 0
   AND NOT EXISTS (SELECT 1 FROM tbl_manu p WHERE p.manu_code = c.menu_upper_code);

\echo
\echo '=== 27-E. VISIBLE rows with no endpoint (dead links; parents with children are fine) ==='
SELECT m.menu_id, m.menu_name
  FROM tbl_manu m
 WHERE NOT m.islock AND m.menu_api_endpoint IS NULL
   AND NOT EXISTS (SELECT 1 FROM tbl_manu c WHERE c.menu_upper_code = m.manu_code);

CREATE TEMP TABLE _scope27 (module TEXT, page TEXT, pattern TEXT) ON COMMIT DROP;
INSERT INTO _scope27 VALUES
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
\echo '=== 27-G. SCOPE CHECK: pages with NO visible menu item under a visible parent (must be empty) ==='
SELECT s.module, s.page
  FROM _scope27 s
 WHERE NOT EXISTS (SELECT 1 FROM tbl_manu m
                    JOIN tbl_manu p ON p.manu_code = m.menu_upper_code AND NOT p.islock
                   WHERE NOT m.islock AND m.menu_api_endpoint ~* s.pattern)
 ORDER BY s.module, s.page;

\echo
\echo '=== 27 SUMMARY ==='
SELECT count(*) AS menu_rows,
       count(*) FILTER (WHERE NOT islock) AS visible_rows,
       count(*) FILTER (WHERE menu_upper_code = 0 AND NOT islock) AS visible_sections
  FROM tbl_manu;

\if :do_commit
COMMIT;
\echo '>>> 27 COMMITTED'
\else
ROLLBACK;
\echo '>>> 27 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
