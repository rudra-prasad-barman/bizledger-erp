BizLedger ERP PostgreSQL fresh-database run order
==============================================

Run from an empty database in this exact order:

For a single executable entry point, run `FULL_DATABASE_BUILD.sql` with psql.
It contains the exact same numbered \ir order listed below.

01_tables.sql
02_functions.sql
03_procedures.sql
04_seed_data.sql
06_user_type_menupermission.sql
07_company_qr_path.sql
08_schema_restructure.sql
09_gst_and_car_addon.sql
10_runtime_functions.sql
11_multibranch_existing_db.sql
12_portfolio_content.sql
13_item_sale_rate_unit.sql
14_step3_item_unit_packs.sql
15_step4_payment_splits.sql
16_step5_weighted_average_stock.sql
17_step6_profit_cash_bank_reports.sql
18_step7_shop_mode_expenses.sql
19_step9_simple_meanings.sql
20_repair_invalid_menu_routes.sql
21_gst_and_quick_entry_pages.sql
22_cash_book_running_balance.sql
23_hsn_primary_unit_quantity.sql
24_hsn_net_returns.sql
25_branch_additive_stock_valuation.sql
26_menu_audit_and_repair.sql
27_menu_repair_fresh_build.sql
28_menu_permission_gaps.sql
29_menu_route_probe_fixes.sql
30_company_jar_stock_table.sql
31_unlock_all_submenus_with_endpoints.sql
32_payment_mode_type.sql
33_bill_stock_message.sql
34_fix_posted_return_stock_cost.sql   (existing databases only - not in FULL_DATABASE_BUILD.sql)
35_report_stock_in_pl_and_balance_sheet.sql
36_loan_next_emi_date.sql
37_menu_dedupe_same_page.sql
38_portfolio_messages.sql

Notes:
- 32 to 36 come from the QA run of 2026-12-06 (see DBScript/CHANGELOG.md):
  32 payment mode save with a mode type; 33 bill "Only X available" message shows the real stock
  and returns take the original voucher's stock cost; 34 recalculates that cost for returns
  posted before 33 (owner decides whether to run it); 35 P&L opening stock includes OPENING
  entries inside the period and the Balance Sheet shows stock in hand (BS profit = P&L profit);
  36 loan next EMI date moves one month per EMI. 33 to 36 roll back unless run with
  `-v do_commit=true`; 32 has no dry-run mode.
- 37 (2026-12-08, owner request) hides 25 duplicate sub-menu rows that opened the same page
  under a second name (islock = TRUE, nothing deleted). Access on the hidden row is first
  copied onto the kept row; the app maps each hidden name to the kept one
  (MenuAccessFilter.LegacyMenuNames). Rolls back unless run with `-v do_commit=true`.
- 38 (2026-12-12) creates tbl_portfolio_message: messages sent from the public website, read in
  Admin > Portfolio > Messages. Re-runnable.
- 26 to 31 are menu repair + audit scripts (30: creates tbl_company_jar_stock where an older
  database never got it; no-op on a fresh build; 31: every sub-menu stays unlocked and gets
  the endpoint of the page that serves it - owner decision, no sub-menu is locked). They roll back (dry run) unless run with
  `-v do_commit=true`; FULL_DATABASE_BUILD.sql sets do_commit=true for them.
  29 points restored HRM / Designation / Jar Stock rows at their real (attribute) routes.
  28 gives menu rows that have no permission row the same access as their parent menu.
  26 fixes rows by menu_id (matches the live database); 27 repeats the fix by
  parent + menu name so it also holds on a fresh build, where menu_ids differ.
  Both must run after 20 (which locks endpoint-less menu rows) and 21.
- The 09/10/11/12/13 names eliminate the previous numbering clash.
- Scripts use re-runnable CREATE OR REPLACE / IF NOT EXISTS patterns where
  applicable; the existing database must not be reset or recreated.
- For an existing database, apply only migrations not already applied.
- `05_patch_log.sql` is an existing-database-only patch and is intentionally
  excluded from the fresh-database entry point.
