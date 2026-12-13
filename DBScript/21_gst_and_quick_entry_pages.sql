-- Point shop GST and quick-entry menus at their user-facing pages.
-- Rollback: restore the previous API endpoints in DBScript/08_schema_restructure.sql.

BEGIN;

UPDATE tbl_manu
   SET menu_api_endpoint = '/Reports/Gst/Index?ReportType=GSTR1',
       islock = FALSE
 WHERE menu_name = 'GSTR-1 Report' AND menu_upper_code = 110;

UPDATE tbl_manu
   SET menu_api_endpoint = '/Reports/Gst/Index?ReportType=GSTR2',
       islock = FALSE
 WHERE menu_name = 'GSTR-2 Purchase GST' AND menu_upper_code = 110;

UPDATE tbl_manu
   SET menu_api_endpoint = '/Reports/Gst/Index?ReportType=GSTR3B',
       islock = FALSE
 WHERE menu_name = 'GSTR-3B Summary' AND menu_upper_code = 110;

UPDATE tbl_manu
   SET menu_api_endpoint = '/Accounting/Voucher/QuickExpense/Index',
       islock = FALSE
 WHERE menu_name = 'Quick Expense Entry' AND menu_upper_code = 90;

UPDATE tbl_manu
   SET menu_api_endpoint = '/Accounting/Voucher/QuickIncome/Index',
       islock = FALSE
 WHERE menu_name = 'Quick Other Income Entry' AND menu_upper_code = 90;

COMMIT;
