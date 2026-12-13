# BizLedger ERP Database Changelog

## Multi-branch support

- Added generated company-scoped branch codes and branch attribution/indexes for
  account openings, vouchers, accounting lines, stock, partner investments,
  payroll, attendance, fleet activity, loan payments, and bank reconciliation
  in the canonical schema.
- Added an idempotent existing-database backfill to each company's first
  (Head Office) branch, including fleet trips/expenses, EMI payments, and bank
  reconciliation, and documented the required `02_functions.sql` /
  `03_procedures.sql` rerun after the patch.
- Added server-enforced branch context and branch-scoped accounting, stock,
  sales, partner-investment, and dashboard report queries.

## 2026-11-29

- Added the missing `tbl_user_type_menupermission` relation used by dashboard,
  menu, and user-admin permission queries.
- Added `06_user_type_menupermission.sql` to migrate legacy per-user grants
  conservatively, and seeded full access for the fresh database administrator type.
- Applied the migration to local `erp_dev` and verified all 61 migrated
  permission rows are available.
- Added the missing optional `company_qr_path` schema field required by
  company setup and report pages; created an additive existing-database migration.

## 2026-11-29

- Rebuilt `erp_dev` twice from the canonical four-file rebuild entry point.
- Verified the Tally schema additions: default `Main Location` godown, 15 Tally primary groups,
  company, ledger, stock item, voucher header, and voucher item-line fields.
- Updated canonical menu seed names to Tally names including Category, SubCategory, Product,
  Raw Materials, Sales Voucher, Purchase Voucher, Receipt, Payment, Journal, Stock Journal,
  Sales Register, Purchase Register, and Stock Journal Register.
- Updated `05_patch_log.sql` for existing-database Tally menu name corrections.
- Verified the seeded reference `CR-NT/0946/26-27` with 450000.00 grand total and -0.60 round-off.

## 2026-11-29

- Added Tally 9 field-match support for company profile, godowns, ledgers, account groups, stock items,
  voucher headers, and voucher item lines in `01_tables.sql`.
- Added `tbl_godown_master` and seeded `Main Location` with `is_default = true`.
- Added all 15 Tally primary account groups and `parent_primary` mappings.
- Added idempotent existing-database migration support in `05_patch_log.sql`; no live data or sample vouchers
  were destroyed during migration verification.

## 2026-11-26

- Created `erp_dev` as a fresh local PostgreSQL database.
- Organized the original SQL inputs under `D:\MVC\DBScript\source_archive\db`.
- Added the canonical [seed source](./04_seed_data.sql) for the test company.
- No source SQL changes were required: `table.txt`, `fn.txt`, and `sp.txt` ran successfully with `ON_ERROR_STOP=1`.
- Fixed `data.txt` seed call to `usp_post_bill`: passed the bank account in `p_bank_account_id` and kept `p_dispatch`/`p_narration` in their correct positions.
- Verified clean rebuild: 32 tables, 68 functions, and 15 procedures.
- Verified `fn_amount_in_words(450000.00)` returns `INR Four Lakh Fifty Thousand Only`.
- Verified company 1 totals equal: Debit 1180.00, Credit 1180.00, difference 0.00.
- Verified seeded sale `SL/0001/26-27` is POSTED and final stock balance is 90.000.
- Phase C1: added `usp_update_company_profile` and `usp_create_financial_year` to `sp.txt`; these procedures validate tenant/user ownership, reject overlapping financial years, and create the standard voucher series.
- Phase C1 verification: profile update persisted, FY `27-28` created with eight voucher series, duplicate/overlapping dates were rejected, and audit entries were recorded.
- Current procedure count is 17 after the two Phase C1 procedures were added.
- Phase C2: added BCrypt-based user creation/password update and tenant-scoped menu permission procedures to `sp.txt`.
- Phase C2 verification: created testuser through the web module, updated its profile, verified BCrypt password matching, and confirmed the permission procedure creates one view/access row.
- Phase C3: added tenant-scoped master procedures for ledgers, cost centres, tax rates, payment modes, and banks.
- Phase C3 verification: created and verified test ledger, cost centre, GST 12% tax rate, payment mode, and bank account; authenticated Masters page returned successfully.
- Phase C4: added `usp_update_party` for tenant-scoped customer/vendor master updates, plus Party Area ADO repository and BizLayer service.
- Phase C4 verification: customer and vendor lists returned DataTables payloads, web customer creation succeeded, and the customer update procedure persisted master and details changes.
- Phase C5: added item upsert and opening-stock synchronization procedures plus the Items and Stock Inventory Area.
- Phase C5 verification: created C5 Test Item, set 50.000 opening stock, adjusted +5.000, verified 55.000 current stock and the fn_stock_register output.
- Structural cleanup: moved Company, Users, and Masters features under the Master MVC Area; added area-local views and imports. Split BizLayer models into AppModel and ViewModel folders and added reusable ado_global helpers in BizLayer and DBLayer.
- Phase C6: added the Billing Area for sale and purchase vouchers, backed by `ado_BillRepository` and BizLayer validation/service. Posting calls the existing `usp_post_bill` in one transaction; the authenticated company and user claims are used, while GST, stock, accounting and rounding remain database-managed.
- Phase C6 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. No database schema or procedure changes were needed.
- Phase C6 database acceptance tests were skipped at the user's request; no GST, stock, or Dr=Cr result is claimed.
- Prompt scope for C14 is present: reusable PDF/Excel export for reports with a black-and-white design. It remains pending after the accounting/report phases.
- Phase C7: added the Accounting Area for receipts, payments, journal and contra vouchers, using the existing posting procedures. Receipt/payment requires one customer/vendor and exactly one settlement account; journal balancing is validated before posting; contra options are limited to cash/bank ledgers.
- Phase C7 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database posting checks were not run at the user's request; no transaction result is claimed.
- Phase C8: added the Fleet Area for vehicle records, trip income, vehicle expenses and profitability reporting. Added `usp_upsert_vehicle` and company/active cash-bank validation to the existing vehicle posting procedures in `sp.txt`.
- Phase C8 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database checks were skipped at the user's request; the new `sp.txt` procedure changes have not been applied to `erp_dev`.
- Phase C9: added the Loans Area for loan master setup, one-time disbursement, EMI posting and outstanding balances. Added `usp_upsert_loan` and strengthened disbursement/EMI validation in `sp.txt`; account and vehicle ledgers are company-scoped, and loan terms are locked after posting begins.
- Phase C9 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database checks were skipped at the user's request; new `sp.txt` procedures and validations have not been applied to `erp_dev`.
- Phase C10: added bank statement-line entry, exact matching against posted unreconciled book entries, later matching/unmatching, and a tenant-scoped reconciliation page. Bank statement Dr/Cr is checked as the inverse of the bank ledger's book Dr/Cr. Added validation and match/unmatch procedures to `sp.txt`; excluded non-posted vouchers from the unreconciled-book function in `fn.txt`.
- Phase C10 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database checks were skipped; C10 SQL source changes have not been applied to `erp_dev`.
- Phase C11: added a Reports Area for day book, ledger statement, trial balance, profit & loss, balance sheet, GST summary, HSN summary, GSTR-1 B2B, receivable aging, and stock register, backed by the existing database report functions. Fixed the balance-sheet function's missing company filter on ledger activity to prevent cross-company data from affecting balances.
- Phase C11 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database report checks were skipped at the user's request; the balance-sheet function fix has not been applied to `erp_dev`.
- Phase C12: added a tenant-scoped Audit Search Area with table, record ID, user, operation, and date filters; 50-row pagination; and expandable before/after JSON snapshots. Password storage is excluded from the audit trail by the existing DB trigger setup.
- Phase C12 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database checks were skipped at the user's request.

## 2026-11-27

- Phase C13: added company branding upload/preview/reset controls and a backup-status screen. Branding accepts only PNG/JPG/JPEG up to 2 MB, validates image signatures, writes files under `wwwroot/client/<companyId>/`, and stores relative paths. Login now selects an active company, displays its sanitized branding, and scopes username/password authentication to that company.
- Login-page refinement: moved the sign-in card to the right on desktop and centered it on mobile, reduced the dark background overlay default to 0.15, and hid the company selector for a single active company. Applied [login_background_clarity.sql](./source_archive/db/login_background_clarity.sql) to `erp_dev` (company 1 now uses 0.15); the solution build passed, and the login response rendered a hidden company ID with no selector.
- Phase C13 backup screen clearly reports that backup execution is not configured in the app; nightly `pg_dump`, 30-day retention, and scratch-database restore validation remain Phase D hosting tasks. No backup or restore was executed.
- Updated the shared AJAX form helper to submit multipart form data when a file input is present.
- Phase C13 build verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Database checks were skipped at the user's request; branding persistence/login were not exercised against `erp_dev`.
- Phase C14: added monochrome PDF and formatted Excel exports for the Reports Area. Export actions reuse the selected report filters and tenant-scoped report service; Excel retains typed date/numeric values and includes filters, frozen headings, and print layout.
- Phase C14 PDF runtime verification generated a valid PDF (`%PDF-`) and XLSX package with worksheet/style parts for a 120-row typed report fixture. `dotnet build BizLedger.sln` and `dotnet build BizLedger.sln -c Release` both succeeded with 0 warnings and 0 errors; `dotnet list package --vulnerable --include-transitive` reported no vulnerable packages.
- PDF generation uses PdfSharpCore under its MIT license; its optional ImageSharp assets are excluded because exports do not render images. No database checks were run.
- Sidebar repair: reorganized the menu into 10 main groups with 39 route-correct submenus, added direct master-tab links and a menu-permissions user selector, and fixed collapsed flyout repositioning. Applied the idempotent [sidebar_menu_repair.sql](./source_archive/db/sidebar_menu_repair.sql) migration to `erp_dev`; new entries inherit only their existing parent-group permissions, leaving the Dashboard-only account restricted. Added shared-layout view starts for the Master, Parties, and Inventory areas. The build passed; all 39 authenticated menu routes returned HTTP 200 with the application shell, and browser checks covered master tabs, collapse/expand flyouts, and the mobile drawer.
- Sidebar follow-up: collapsed desktop flyouts now close the previous submenu when a different main group opens, and collapsing a sidebar with multiple groups open keeps just one flyout. The sidebar background now matches the header navy, with contrast-adjusted labels, icons, hover states, and readable flyout links. Build, JavaScript syntax, desktop flyout switching, and mobile drawer checks passed.
- UI Upgrade Step 1: refreshed the shared Bootstrap layout with the 56px navy top bar, company branding, user dropdown, responsive 260px/72px sidebar, independent content scrolling, breadcrumbs, footer, and remembered sidebar state. Added a separate branded login layout, local Bootstrap Icons assets, and default PNG branding fallbacks. Menus remained static for that step. Database unchanged.
- UI Step 1 verification: solution build succeeded with 0 warnings/errors. Browser preview confirmed desktop/mobile layout, collapsed state persistence across reload, mobile drawer open/close, and the standalone login visual. Temporary preview files were removed.
- UI Part A: replaced the hardcoded main-menu links with permission-scoped menu groups and submenu links. Main groups are buttons backed by Bootstrap Collapse; open groups persist per company/user in localStorage. Added a company/user-keyed in-memory menu cache, active submenu matching, collapsed-sidebar flyouts, and mobile drawer handling. Updated default branding references to the PNG assets present in `wwwroot/img`.
- UI Part A diagnosis: the old main menus were links and had no expansion handler, so their default navigation occurred; `app.layout.js` handled only sidebar collapse and was loaded before the dependencies/markup. Bootstrap CSS/JS are present locally (5.1.0), so missing Bootstrap assets were not the cause. The browser check initially found missing SVG fallback images; references were corrected to the existing PNG files.
- UI Part A verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors. Browser preview verified main-menu open/close without URL changes, multiple open groups, per-user open-state restoration, collapsed flyout/title, mobile drawer close, and submenu navigation. No 404s, failed requests, or console errors remained.
- Updated `db/data.txt` to seed menu parents and route-correct submenu endpoints; the seed was not executed. No database was queried or changed, so DB-backed menu acceptance remains unverified.
- UI Part B: upgraded the locally vendored Bootstrap distribution to 5.3.9, retained local Bootstrap Icons, and redesigned Ledger Master and the Sale/Purchase voucher form with Bootstrap 5 layouts, validation feedback, sticky actions, responsive totals, and local/interstate tax calculations. Added company-scoped payment mode, bank, vehicle, item tax, and secondary-unit options to bill entry; no SQL or database changes were made.
- UI Part B verification: `dotnet build BizLedger.sln --no-restore` passed with 0 warnings and 0 errors; changed JavaScript passed `node --check`. Browser preview using the local assets verified responsive phone/desktop layout, form validation, ISO date values, line add/remove, Enter/Ctrl+S/Esc behavior, GST/rounding and amount-in-words, mocked successful and validation-error saves, read-only state, and print styling. No browser console errors or failed local asset requests were observed. No database was queried or changed.
- Part C database step: added `dashboard.sql` with `fn_dashboard_sales_purchase`, `fn_dashboard_kpis`, and `fn_bank_balances`. Applied all three functions to local `erp_dev` in one transaction. Their helper functions from `fn.txt` were already installed; `fn.txt` was not replayed because it also drops and recreates triggers unrelated to this step.
- Part C SQL tests (company 1, 2026-01-01 through 2026-11-27): ran `SELECT * FROM fn_dashboard_sales_purchase(1, DATE '2026-01-01', DATE '2026-11-27', 'MONTH');`, `SELECT * FROM fn_dashboard_kpis(1, DATE '2026-01-01', DATE '2026-11-27', DATE '2026-11-27');`, and `SELECT account_id, balance, dr_cr FROM fn_bank_balances(1, DATE '2026-11-27');`. Sales/purchase series totals matched posted voucher totals; KPI sales, purchases, income, expenses, net profit, cash/bank, receivables, and payables matched their source functions/ledger balances. Two active bank accounts returned two rows with zero mismatches. DAY/WEEK/MONTH intervals, `fn_period_summary`, and `fn_item_stock_summary` were also executed successfully.
- Part C backend step: added typed dashboard response models, BizLayer date-range/mapping logic, a tenant-scoped PostgreSQL repository, and authenticated `GET /Home/DashboardData`. Company and user IDs come only from authenticated claims; dashboard access and card visibility follow `can_view` permissions. No database changes were made.
- Part C backend verification: `dotnet build BizLedger.sln --no-restore` passed with 0 warnings and 0 errors. A temporary service harness verified supported ranges, DAY/WEEK/MONTH interval thresholds, custom-range validation, permission denial/masking, authorized series-to-KPI totals, and camel-case JSON response keys. An unauthenticated HTTP request to `/Home/DashboardData` redirected to login (302), confirming the route is registered and protected.
- At Step 4, the existing `erp_dev` user had Dashboard permission but no Billing, Customer Master, or Vendor Master menu permissions, so a full-access authenticated JSON response was not tested. No credentials or permissions were changed. Step 5 later exercised the live endpoint with this Dashboard-only user and verified the restricted cards/series were omitted.
- Part C frontend step: replaced the Dashboard placeholder with a responsive summary, remembered range selector/custom date filters, permission-aware KPI cards, local Chart.js 4.5.1 charts, bank balance cards, low-stock inventory table, and a DataTables recent-voucher list. KPI cards open the corresponding report or bill list. Voucher-number links open the matching bill/accounting list with its search prefilled; other voucher types open the day book for that date because the app has no individual detail-view actions for them.
- Part C frontend verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors; `node --check` passed for `dashboard.js`. Live browser checks confirmed the default/current-day/custom ranges, a single JSON request per change without page navigation, invalid date rejection, localStorage restoration, report/bill/voucher links, chart rendering, DataTables operation, responsive two-column mobile cards, permission-based card hiding, and low-stock badges using a mocked authorized response. The actual user’s dashboard loaded successfully with restricted billing/customer/vendor cards hidden. No browser console errors or failed asset requests were observed; no database changes were made.

## 2026-11-27 (V2)
- Applied the procedure and helper/function rename map across SQL and C# call sites.
- Added `usp_sale_post`, `usp_purchase_post`, `usp_receipt_post`, and `usp_payment_post` wrappers over the shared bill and settlement cores.
- Rebuilt `erp_dev` successfully from `table.txt`, `fn.txt`, `sp.txt`, `data.txt`, and `dashboard.sql`.
- Verified `fn_get_amount_words(450000.00)`, 32 tables, 35 functions, 35 procedures, and a balanced seeded posting.
- Added Tally V2 payment, voucher header, voucher item, item, party, and plain-password schema columns.
- Seeded five payment modes, tax slabs, gateway menus, and the `Password Master` menu.
- Replaced password hashing storage and login comparison with owner-approved plain-text `pass_master.password_text`.
- Added `usp_password_upd` and the Password Master screen; password change/restore and wrong-password rejection were database-tested.
- Added Tally-style title bar, fixed key hints, square controls, yellow active fields, and keyboard navigation.
- Added QuestPDF package support and created `ERP_DATABASE_CREATE.txt` and `PROJECT_DETAILS.txt`.
- Created legacy `BizLedger.sln` and verified it builds with 0 warnings and 0 errors.
- Cleaned build/cache and demo candidates, with `.gitignore` protecting generated outputs and secrets.

## 2026-11-27 (final V2 verification)
- Added a dedicated access-denied view and fixed the V2 menu-name permission resolver for Sales, Purchase, vouchers, fleet, loans, reports, users, and company settings.
- Fixed stale AJAX form refresh variable.
- Vendored DataTables 2.1.8 locally and removed the layout dependency on `js/site.js`.
- Posted the named 450000.00 sale sample (`CR-NT/0946/26-27`) through `usp_sale_post`; taxable 381356.44, CGST 34322.08, SGST 34322.08, round-off -0.60, grand total 450000.00.
- Verified company 1 posting balance after the sample: Debit 451180.60, Credit 451180.60.
- Tested Password Master live in the browser, then restored the admin password.
- Tested live 403 behavior with a temporary restricted staff account; the account was deactivated after verification.
- Verified the live Sales form and Trial Balance report route; PDF export initiated a browser download.
- Final build: `dotnet build D:\MVC\BizLedger.Web\BizLedger.sln --no-restore`, 0 warnings, 0 errors.

## 2026-11-27 (continued browser/export verification)
- Enabled HTTP cookie transport only for Development hosting; production remains HTTPS-only.
- Verified Trial Balance PDF export: HTTP 200, `%PDF-` signature, 60093 bytes.
- Verified Trial Balance XLSX export: HTTP 200, `PK` ZIP signature, 8343 bytes.
- Verified Trial Balance PostgreSQL totals: Debit 451180.60, Credit 451180.60.
- Confirmed report controller export data is routed through ReportService/ReportRepository `fn_rpt_*` functions.
- Sale invoice PDF with dispatch/e-Way block remains pending.

## 2026-11-28

- Added tenant-scoped Sale/Purchase invoice fetch and Print/PDF action.
- Added a formal two-page Bill of Supply/e-Way Bill PDF template: seller, party, consignee, invoice metadata, item table, HSN summary, bank/signatory, e-Way details, address details, goods table, and direct QR module rendering.
- Verified posted Sale voucher 2 downloads as application/pdf with a valid `%PDF-` signature and exactly two PDF page objects.
- Added the Bill of Supply with e-Way Bill entry under Vouchers, with Sales-equivalent permissions; applied the idempotent `menu_bill_supply.sql` update to `erp_dev`.
- Confirmed `tbl_manu` contains 9 main groups, 48 submenu rows, and no orphaned submenu rows.
- Changed sidebar submenus to start collapsed on each page load and to keep only one group open at a time; added responsive Sale Entry and Purchase Entry header shortcuts.
- Payment mode is not included in the Bill of Supply PDF; Cash remains available for valid accounting settlements.

## 2026-11-28 — MASTER_TASK_V3 Step 5: Database-backed menus

- Confirmed the V3 menu tree in `erp_dev` has 12 main menus and 60 submenus in the requested order.
- Corrected menu endpoints in `04_seed_data.sql` and applied the idempotent updates in `05_patch_log.sql`; verified no duplicate endpoints remain, including distinct entry/list and bank deposit/withdrawal routes.
- Sidebar menu groups now use database permissions, main groups expand without navigating, and supported-but-unbuilt menu destinations use an authenticated, permission-aware placeholder.
- Updated controller permission mappings and Dashboard/card visibility to use the V3 menu labels and routes. Sidebar open/closed group state is saved per company/user.
- Verified the dashboard permission query against `erp_dev`. A rolled-back `can_view` denial removed the Product menu row from the permission-filtered result, with the original permission restored.
- `dotnet build D:\MVC\BizLedger.sln --no-restore` passed with 0 warnings and 0 errors; `app.layout.js` passed `node --check`. An unauthenticated request to a fallback route redirected to `/Account/Login` (302).
- Authenticated browser navigation, active highlighting, and remembered-state behavior were not browser-tested because the available Chrome window was in active user use and was left untouched.
- Verification: solution build passed with 0 warnings/errors, the sidebar JavaScript passed `node --check`, and the local login endpoint returned HTTP 200. Menu permissions were verified in PostgreSQL; authenticated page rendering was not verified in the smoke test.
- 2026-11-28: Restructured the workspace into the requested root layout. Created canonical `01_tables.sql` through `04_seed_data.sql`, the psql rebuild entry point, readme, and patch index. Preserved original SQL inputs and migration scripts under `source_archive`; no database was rebuilt or changed by this layout step.

## 2026-11-28 — MASTER_TASK_V3 Step 2: Database Changes

- Renamed the canonical voucher-series table to `tbl_code_sequence`, added master entity codes and `fn_get_next_code`, and updated company/FY setup to seed voucher and master sequences.
- Added tenant-scoped Admin, Item, Partner, Stock Entry, and HRM tables, including customer/distributor and customer/vendor ICard fields; added the Capital Account group and `SYS_EXP_SALARY`.
- Added stock-entry, partner-investment, salary-generation, and salary-payment procedures, plus cash book, bank book, sale register, daily sales, and partner-investment reports.
- Replaced the old menu seed with the specified 12 main menus and 60 submenus; the seeded administrator has view/add/update/delete/export rights on all 72 entries.
- Added the V3 existing-schema ALTER/rename patch to `05_patch_log.sql`; applied it to the rebuilt V3 database to confirm it safely skips already-applied changes.
- Rebuilt `erp_dev` from `ERP_DATABASE_CREATE.txt` after confirming the pre-V3 backup remained available. The final schema has 50 tables, two posted sales, and a balanced trial balance of 551,180.60 Dr and 551,180.60 Cr.
- Verified the posted `CR-NT/0946/26-27` sample at 450,000.00 (taxable 381,356.44; CGST/SGST 34,322.08 each; round-off -0.60).
- Database acceptance checks passed: all five new report helpers returned rows; salary generation/payment worked and repeat generation was rejected; stock IN/OUT worked and an excessive OUT was rejected. Temporary workflow-test rows were rolled back, leaving only the canonical seed.

## 2026-11-28 — MASTER_TASK_V3 Step 3: Global Reusable Code

- Added shared BizLayer models/results/services, DBLayer ADO/session/settings helpers, and the generic CRUD controller, JSON response helper, and database-backed permission filter.
- Added common DataTables, AJAX form, formatting, keyboard, and CRUD JavaScript helpers under `BizLedger.Web\wwwroot\scripts\common`; none are loaded by existing screens or `_Layout.cshtml`.
- Extended `fn_get_user_right` with `VIEW` checks using `tbl_menupermission`; updated both the canonical function script and the existing-database patch.
- Applied the updated function to `erp_dev`; allowed VIEW and ADD checks returned true, while a missing permission returned false.
- Verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings/errors, and all five new JavaScript files passed `node --check`.
- Step 3 is complete. Step 4 folder restructuring and screen integration have not started.

## 2026-11-28 — MASTER_TASK_V3 Step 6: Admin

- Added company-scoped Branch, UserType, and Designation create/edit/list access in `AdoAdmin`; Designation reuses the table shared with HRM. Added Accounts Group creation/listing with same-company parent validation and entity Code Sequence list/advance operations.
- Added optional branch, user-type, and designation assignments to User Master create/edit. Extended `usp_user_ins` and `usp_user_upd` to validate active same-company references and persist the nullable foreign keys, while allowing an unchanged assignment to a subsequently deactivated master; updated `03_procedures.sql` and the existing-database patch.
- Added an entry point from Company Profile to the existing validated logo/login-background upload screen and used Company Profile permissions for it.
- Applied `05_patch_log.sql` repeatedly to `erp_dev`. Rolled-back transactions verified Admin master inserts, user create/update with all three assignments, retaining unchanged inactive assignments, and advancing an entity code sequence. No test rows or sequence changes remain.
- Solution build passed with 0 warnings/errors. Login returned HTTP 200; all five new Admin endpoints redirected unauthenticated requests to login. Authenticated browser interaction was not available for verification.

## 2026-11-29 — MASTER_TASK_V3 Step 6: Partner

- Added the Partner create/edit/deactivate flow, PTR code generation, partner capital-ledger creation under `Capital Account`, partner ICard print view, and partner investment posting through `usp_partner_investment_post`.
- Added Partner ADO/service/interface/view-model/controller/views and `BizLedger.Web\wwwroot\scripts\partner\partner.js`; registered the ADO and Partner service in DI.
- Added canonical `usp_partner_upd` and the existing-database patch entry; Partner menu endpoints are updated in `05_patch_log.sql`.

## 2026-11-29 -- MASTER_TASK_V3 Step 6: Distributor

- Added Distributor create/edit/deactivate/list and ICard print features. Distributor data is stored in the canonical customer tables with `party_category='DISTRIBUTOR'`, customer-detail contact/photo/ICard fields, and a linked `Sundry Debtors` ledger.
- Added `usp_distributor_upsert` to canonical `03_procedures.sql` and the matching existing-database patch in `05_patch_log.sql`; applied the patch to `erp_dev`. Existing Distributor seed menu routes are preserved and reinforced by the patch.
- Rolled-back PostgreSQL acceptance checks passed for create/update, category, linked-ledger name, and photo/ICard persistence. Verified no acceptance rows remained. Solution build passed with 0 warnings/errors; Distributor JavaScript syntax passed; protected list and ICard routes redirected unauthenticated requests to login.
- Authenticated page submission and print rendering remain unverified. Vendor is not included in this stage.

## 2026-11-29 -- MASTER_TASK_V3 Step 6: Vendor (6.17-6.18)

- Added company-scoped Vendor create/edit/deactivate/list and Vendor ICard print screens. Vendor creation allocates the next `VND` code for the current financial year and creates a linked `Sundry Creditors` ledger.
- Added `usp_vendor_upsert` to canonical `03_procedures.sql` and the matching existing-database patch in `05_patch_log.sql`; the patch adds the already-canonical photo/ICard columns when absent and reinforces the Vendor menu endpoints.
- Added Vendor ADO/interface, BizLayer model/service, protected controller/views, validated photo upload/preview, ICard print JavaScript, menu-permission mappings, and service registrations.
- Applied `05_patch_log.sql` to `erp_dev`. A rolled-back acceptance transaction passed for generated `VND-0001`, linked ledger creation/update, vendor details and ICard/photo persistence, and immutable generated code; a follow-up check confirmed no acceptance rows or sequence change remained.
- Verification: `dotnet build BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors; `vendor.js` passed `node --check`; unauthenticated Vendor list and ICard requests redirected to login (302).
- Authenticated form submission, actual photo upload, and browser print rendering were not exercised because no authenticated test browser session was available. Stop after Vendor.

## 2026-11-29 -- MASTER_TASK_V3 Step 6: Stocks (6.19-6.20)

- Implemented protected Stock Entry IN/OUT screens with multiple item lines and a Stock Entry List with inclusive from/to date and type filters. Database posting uses `usp_stock_entry_post`, which writes signed stock transactions and rejects an OUT exceeding available stock.
- Added Stocks ADO/interface, BizLayer records/service/interface, input/list view models, controller, views, client-side line add/remove script, DI registration, and Stocks menu permission mapping. The canonical seed already had the correct entry/list endpoints; the patch now reapplies them and installs the canonical posting procedure for existing databases.
- Applied `05_patch_log.sql` to `erp_dev`. A rolled-back acceptance transaction verified IN, valid OUT, excess-OUT rejection, and date/type filtering; follow-up confirmed zero test entries remained.
- Verification: `dotnet build BizLedger.sln --no-restore` passed with 0 warnings and 0 errors; `stock-entry.js` passed `node --check`; unauthenticated entry and list routes redirected to login (302).
- Authenticated form submission, list rendering/filtering, and browser add/remove interactions remain unverified because no authenticated test browser session was available. Stop after Stocks; Purchase is outside scope.

## 2026-11-29 -- TALLY_FIELD_MATCH_PROMPT Step 2: Tally Database Fields

- Added the Tally company profile fields and made `tbl_company_profile.website` the canonical website field. The canonical `tbl_company_details` definition no longer includes `website_url`; the existing-database patch copies its values to the new field and keeps the legacy column untouched to avoid a destructive drop.
- Added `tbl_godown_master`, its one-default-per-company constraint, `Main Location` seed, and company-scoped voucher-line godown reference. Added `maintain_godowns` with the requested default of false.
- Added ledger mailing, registration, contact, and bank fields; `acc_account_group.parent_primary`; and all 15 Tally primary groups, with existing system groups mapped to their primary heading.
- Added stock-group, alias, alternate-unit, opening quantity/rate, and taxability fields. Existing `category_id`, `gst_nature`, opening stock/rate, and alternate-unit data are copied to the new fields without removing the originals; `standard_rate` remains intact.
- Added voucher item alternate quantity and voucher-header party/order/dispatch/bank/instrument fields. Existing `discount_percent`, `per_unit`, bill-of-lading, cheque number, and cheque date fields are retained.
- Updated company-profile reads, writes, and invoice website lookup to use `tbl_company_profile.website`.
- Applied the additive section of `05_patch_log.sql` to the existing `erp_dev` database twice; both runs succeeded. Verified all 49 requested/preserved columns, category-to-stock-group and opening-stock copies, one default `Main Location`, 15 marked primary groups, website migration, and unchanged sample sale amounts.
- The database currently contains company and voucher data, so a destructive rebuild was not run. The documented `ERP_DATABASE_CREATE.txt` entry point completed successfully inside a transaction-scoped validation schema in `erp_dev`; the transaction was rolled back and the existing public schema/data were preserved.
- `dotnet build D:\MVC\BizLedger.sln --no-restore` succeeded with 0 warnings and 0 errors.

### Step 2 checklist

- [x] 4.1 Godown master, Main Location default, and nullable voucher-line godown FK.
- [x] 4.2 Company profile fields, defaults, and website value migration. Existing `website_url` remains as an unused compatibility column in `erp_dev` because drops were prohibited; clean rebuilds have only `tbl_company_profile.website`.
- [x] 4.3 Ledger fields and registration-type constraint.
- [x] 4.4 `parent_primary` and the 15 Tally primary groups.
- [x] 4.5 Stock-item fields and category/opening/taxability migration copies.
- [x] 4.6 Alternate quantity added; existing discount and unit fields retained.
- [x] 4.7 Voucher header additions; existing bill-of-lading and cheque fields retained.
- [x] 4.8 Voucher numbering unchanged.

Section 4 checklist: 8/8. Rebuilding the populated `erp_dev` remains intentionally skipped to preserve data and comply with the no-drops requirement.

## 2026-12-08 -- Side menu: one row per page

- Added `37_menu_dedupe_same_page.sql`: 25 sub-menu rows that opened the same page as another
  row under a different name are hidden (`islock = TRUE`; no row deleted). Kept rows: Ledger,
  Account Groups, Designation Master (Admin), Product Master, Partner Investment,
  Add / Manage Vendors, Stock Journal, Stock Journal Register, New Purchase Bill, New Sale Bill,
  Sales Register, Receipt, Payment, Bank Deposit Entry, Bank Withdrawal Entry, Journal, the
  seven reports under GST & Reports, Car Trip & Income, Car Expense & Driver Pay.
- View / add / edit / delete / export / approve rights on each hidden row were OR-ed onto the
  kept row first (user and user-type permission tables), so no user lost access.
- `BizLedger.Web/Filters/MenuAccessFilter.cs` maps each hidden name to the kept name.
- Applied to `bizledger`, `bizledger_qa` and `bizledger_demo`; check "page listed twice" is empty.
