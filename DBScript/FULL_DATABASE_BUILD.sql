-- BizLedger ERP full fresh-database executable entry point.
-- Run only against a newly created empty database:
-- psql -h localhost -U postgres -d erp_fresh -v ON_ERROR_STOP=1 -f FULL_DATABASE_BUILD.sql
-- This file preserves every numbered migration and does not drop the database.

\ir 01_tables.sql
\ir 02_functions.sql
\ir 03_procedures.sql
\ir 04_seed_data.sql
\ir 06_user_type_menupermission.sql
\ir 07_company_qr_path.sql
SELECT set_config('app.user_id','1',FALSE);
SELECT set_config('app.branch_bcode','001',FALSE);
UPDATE tbl_voucher_master
   SET paid_amount=0,
       balance_due=transaction_amount
 WHERE paid_amount=transaction_amount
   AND balance_due=transaction_amount
   AND voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN');
\ir 08_schema_restructure.sql
\ir 09_gst_and_car_addon.sql
\ir 10_runtime_functions.sql
\ir 11_multibranch_existing_db.sql
\ir 12_portfolio_content.sql
\ir 13_item_sale_rate_unit.sql
\ir 14_step3_item_unit_packs.sql
\ir 15_step4_payment_splits.sql
\ir 16_step5_weighted_average_stock.sql
\ir 17_step6_profit_cash_bank_reports.sql
\ir 18_step7_shop_mode_expenses.sql
\ir 19_step9_simple_meanings.sql
\ir 20_repair_invalid_menu_routes.sql
\ir 21_gst_and_quick_entry_pages.sql
\ir 22_cash_book_running_balance.sql
\ir 23_hsn_primary_unit_quantity.sql
\ir 24_hsn_net_returns.sql
\ir 25_branch_additive_stock_valuation.sql
-- 26 to 31 and 33, 35, 36, 37 roll back unless do_commit is true (they double as dry-run audits).
\set do_commit true
\ir 26_menu_audit_and_repair.sql
\ir 27_menu_repair_fresh_build.sql
\ir 28_menu_permission_gaps.sql
\ir 29_menu_route_probe_fixes.sql
\ir 30_company_jar_stock_table.sql
\ir 31_unlock_all_submenus_with_endpoints.sql
\ir 33_bill_stock_message.sql
\ir 35_report_stock_in_pl_and_balance_sheet.sql
\ir 36_loan_next_emi_date.sql
\ir 37_menu_dedupe_same_page.sql
\unset do_commit
-- 32 has no dry-run mode (CREATE OR REPLACE PROCEDURE only).
\ir 32_payment_mode_type.sql
-- 34 (fixes the cost of returns posted before 33) is for existing databases only; not run here.

-- 38: messages from the public website (Admin > Portfolio > Messages)
\ir 38_portfolio_messages.sql
