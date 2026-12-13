using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.WebUtilities;

namespace BizLedger.Web.Services;

public sealed class LegacyMenuRouteMiddleware
{
    private sealed record RouteAlias(string Path, string Query);

    private static readonly IReadOnlyDictionary<string, RouteAlias> Aliases =
        new Dictionary<string, RouteAlias>(StringComparer.OrdinalIgnoreCase)
        {
            ["/Dashboard/Index"] = new("/Home/Index", ""),
            ["/CompanyMaster/Index"] = new("/Master/Company/Setup", ""),
            ["/CodeSequenceMaster/Index"] = new("/Admin/CodeSequence/Index", ""),
            ["/UserMaster/Index"] = new("/Master/Users/Index", ""),
            ["/MenuPermission/Index"] = new("/Master/Users/MenuPermissions", ""),
            ["/BranchMaster/Index"] = new("/Admin/Branch/Index", ""),
            ["/UserTypeMaster/Index"] = new("/Admin/UserType/Index", ""),
            ["/DesignationMaster/Index"] = new("/Admin/Designation/Index", ""),
            ["/BankAccountMaster/Index"] = new("/Master/Masters/Index", "section=bank"),
            ["/LedgerMaster/Index"] = new("/Master/Masters/Index", "section=ledger"),
            ["/AccountsGroupMaster/Index"] = new("/Admin/AccountsGroup/Index", ""),
            ["/Category/Index"] = new("/Item/Category/Index", ""),
            ["/SubCategory/Index"] = new("/Item/SubCategory/Index", ""),
            ["/AdminProduct/Index"] = new("/Item/Product/Index", ""),
            ["/RawMaterial/Index"] = new("/Item/RawMaterial/Index", ""),
            ["/RawMaterial/Mapping"] = new("/Item/ProductRawMaterial/Index", ""),
            ["/CompanyStock/Index"] = new("/Item/JarStock/Index", ""),
            ["/Partner/Index"] = new("/Partner/Partner/Index", ""),
            ["/Partner/PartnerICardPrint"] = new("/Partner/Partner/ICard", ""),
            ["/Partner/PartnerInvestment"] = new("/Partner/Partner/Investment", ""),
            ["/Customer/Index"] = new("/Distributor/Party/Index", ""),
            ["/Customer/DistributorICardPrint"] = new("/Distributor/Party/ICard", ""),
            ["/Vendor/Index"] = new("/Vendor/Party/Index", ""),
            ["/Stock/Index"] = new("/Stocks/Stock/Entry", ""),
            ["/Stock/StockEntryReportIndex"] = new("/Stocks/Stock/Index", ""),
            ["/Purchase/Index"] = new("/Billing/Bill/Create", "billType=PURCHASE"),
            ["/Purchase/PurchaseInvoiceList"] = new("/Billing/Bill/Index", "billType=PURCHASE"),
            ["/Sale/Index"] = new("/Billing/Bill/Create", "billType=SALE"),
            ["/Sale/SaleInvoiceList"] = new("/Billing/Bill/Index", "billType=SALE"),
            ["/PaymentVoucher/Index"] = new("/Accounting/Voucher/Create", "voucherType=PAYMENT"),
            ["/ReceivedVoucher/Index"] = new("/Accounting/Voucher/Create", "voucherType=RECEIPT"),
            ["/BankDepositEntry/Index"] = new("/Accounting/Voucher/Create", "voucherType=CONTRA&menu=Bank%20Deposit%20Entry"),
            ["/BankWithdrawlEntry/Index"] = new("/Accounting/Voucher/Create", "voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry"),
            ["/TrailBalance/Index"] = new("/Reports/Reports/Index", "ReportType=trial-balance"),
            ["/LedgerReport/Index"] = new("/Reports/Reports/Index", "ReportType=ledger"),
            ["/CashBook/Index"] = new("/Reports/Reports/Index", "ReportType=cash-book"),
            ["/Bankbook/Index"] = new("/Reports/Reports/Index", "ReportType=bank-book"),
            ["/DayBook/Index"] = new("/Reports/Reports/Index", "ReportType=day-book"),
            ["/ProfitAndLoss/Index"] = new("/Reports/Reports/Index", "ReportType=profit-loss"),
            ["/BalanceSheetReport/Index"] = new("/Reports/Reports/Index", "ReportType=balance-sheet"),
            ["/Stock/StockAvailabilityIndex"] = new("/Reports/Reports/Index", "ReportType=stock-summary"),
            ["/Sale/SaleEntryListReport"] = new("/Reports/Reports/Index", "ReportType=sale-register"),
            ["/Sale/DailySaleReport"] = new("/Reports/Reports/Index", "ReportType=sales-daily"),
            ["/Partner/PartnerInvestmentReport"] = new("/Reports/Reports/Index", "ReportType=partner-investment"),
            ["/Reports/CashBook/Index"] = new("/Reports/Reports/Index", "ReportType=cash-book"),
            ["/Reports/BankBook/Index"] = new("/Reports/Reports/Index", "ReportType=bank-book"),
            ["/Reports/StockAvailability/Index"] = new("/Reports/Reports/Index", "ReportType=stock-summary"),
            ["/Reports/SaleRegister/Index"] = new("/Reports/Reports/Index", "ReportType=sale-register"),
            ["/Reports/SalesDaily/Index"] = new("/Reports/Reports/Index", "ReportType=sales-daily"),
            ["/Reports/PartnerInvestment/Index"] = new("/Reports/Reports/Index", "ReportType=partner-investment"),
            ["/Loans/Loan/EmiList"] = new("/Loans/Loan/Outstanding", "menu=CAR%20LOAN%20EMI"),
            ["/Fleet/Fleet/Compliance"] = new("/Fleet/Fleet/Index", "menu=VEHICLE%20COMPLIANCE"),
            ["/DepartmentMaster/Index"] = new("/HRM/Department/Index", ""),
            ["/EmployeeRegistration/Index"] = new("/HRM/Employee/Index", ""),
            ["/EmpSalaryMaster/Index"] = new("/HRM/Salary/Index", ""),
            ["/InOutTime/Index"] = new("/HRM/Attendance/Punches", ""),
            ["/SalaryGenerate/Index"] = new("/HRM/Salary/Generate", ""),
            ["/SalaryPayment/Index"] = new("/HRM/Salary/Payments", ""),
            ["/Attendance/Index"] = new("/HRM/Attendance/Index", ""),
            ["/HRM/Designation/Index"] = new("/Admin/Designation/Index", "")
        };

    private readonly RequestDelegate _next;

    public LegacyMenuRouteMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        {
            var originalPath = context.Request.Path.Value ?? string.Empty;
            if (Aliases.TryGetValue(originalPath, out var alias))
            {
                var existingQuery = context.Request.Query;
                var aliasQuery = QueryHelpers.ParseQuery(alias.Query);
                var queryBuilder = new QueryBuilder();

                foreach (var pair in existingQuery)
                {
                    if (!aliasQuery.ContainsKey(pair.Key))
                    {
                        foreach (var value in pair.Value)
                        {
                            queryBuilder.Add(pair.Key, value ?? string.Empty);
                        }
                    }
                }

                foreach (var pair in aliasQuery)
                {
                    foreach (var value in pair.Value)
                    {
                        queryBuilder.Add(pair.Key, value ?? string.Empty);
                    }
                }

                context.Request.Path = alias.Path;
                context.Request.QueryString = queryBuilder.ToQueryString();
            }
        }

        await _next(context);
    }
}
