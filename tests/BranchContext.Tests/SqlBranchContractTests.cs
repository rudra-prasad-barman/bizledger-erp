using System.Text.RegularExpressions;

namespace BranchContext.Tests;

public sealed class SqlBranchContractTests
{
    [Theory]
    [InlineData("08_schema_restructure.sql")]
    [InlineData("11_multibranch_existing_db.sql")]
    [InlineData("14_step3_item_unit_packs.sql")]
    [InlineData("15_step4_payment_splits.sql")]
    [InlineData("16_step5_weighted_average_stock.sql")]
    [InlineData("17_step6_profit_cash_bank_reports.sql")]
    [InlineData("18_step7_shop_mode_expenses.sql")]
    [InlineData("19_step9_simple_meanings.sql")]
    [InlineData("20_repair_invalid_menu_routes.sql")]
    [InlineData("21_gst_and_quick_entry_pages.sql")]
    [InlineData("22_cash_book_running_balance.sql")]
    [InlineData("23_hsn_primary_unit_quantity.sql")]
    [InlineData("24_hsn_net_returns.sql")]
    [InlineData("25_branch_additive_stock_valuation.sql")]
    public void BranchMigrationsDoNotDropColumnsOrTables(string fileName)
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

        Assert.DoesNotMatch(@"(?i)\bDROP\s+(?:COLUMN|TABLE)\b", sql);
    }

    [Fact]
    public void HsnSummaryNetsSalesAndPurchaseReturns()
    {
        var sql = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "24_hsn_net_returns.sql"));

        Assert.Contains("'SALE_RETURN'", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("'PURCHASE_RETURN'", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("THEN -d.qty_primary ELSE d.qty_primary END", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("THEN -d.taxable_value ELSE d.taxable_value END", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MenuRouteRepairLocksInvalidChildRoutesWithoutDeletingMenuRows()
    {
        var sql = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "20_repair_invalid_menu_routes.sql"));

        Assert.Contains("SET islock = TRUE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("menu_api_endpoint IS NULL", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE FROM tbl_manu", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GstAndQuickEntryMenusPointToHtmlPages()
    {
        var sql = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "21_gst_and_quick_entry_pages.sql"));

        Assert.Contains("/Reports/Gst/Index?ReportType=GSTR1", sql);
        Assert.Contains("/Reports/Gst/Index?ReportType=GSTR2", sql);
        Assert.Contains("/Reports/Gst/Index?ReportType=GSTR3B", sql);
        Assert.Contains("/Accounting/Voucher/QuickExpense/Index", sql);
    }

    [Fact]
    public void ReportAndDashboardFunctionsAcceptBranchCode()
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "02_functions.sql"));
        var functions = Regex.Matches(
            sql,
            @"(?is)CREATE\s+(?:OR\s+REPLACE\s+)?FUNCTION\s+(fn_(?:rpt|dash)_\w+)\s*\((.*?)\)\s*RETURNS");

        Assert.NotEmpty(functions);
        var missingBranchCode = functions
            .Cast<Match>()
            .Where(function => !Regex.IsMatch(function.Groups[2].Value, @"(?i)\bp_bcode\b"))
            .Select(function => function.Groups[1].Value);

        Assert.Empty(missingBranchCode);
    }

    [Theory]
    [InlineData("usp_sale_post")]
    [InlineData("usp_purchase_post")]
    [InlineData("usp_sale_return_post")]
    [InlineData("usp_purchase_return_post")]
    [InlineData("usp_receipt_post")]
    [InlineData("usp_payment_post")]
    [InlineData("usp_quick_voucher_post")]
    [InlineData("usp_contra_post")]
    [InlineData("usp_stock_entry_post")]
    [InlineData("usp_partner_investment_post")]
    [InlineData("usp_salary_generate")]
    [InlineData("usp_salary_payment_post")]
    public void PostingProcedureAcceptsBranchCode(string procedureName)
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "03_procedures.sql"));
        var pattern = $@"(?is)CREATE\s+(?:OR\s+REPLACE\s+)?PROCEDURE\s+{Regex.Escape(procedureName)}\s*\((.*?)\)\s*LANGUAGE";
        var procedure = Regex.Match(sql, pattern);

        Assert.True(procedure.Success, $"Procedure {procedureName} was not found.");
        Assert.Matches(@"(?i)\bp_bcode\b", procedure.Groups[1].Value);
    }
}
