using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly DashboardRepository _repository;

    public DashboardService(DashboardRepository repository)
    {
        _repository = repository;
    }

    public async Task<DashboardPermissions> GetPermissionsAsync(int companyId, int userId)
    {
        if (companyId <= 0 || userId <= 0)
        {
            throw new ArgumentException("A valid company and user are required.");
        }

        var access = await _repository.GetPermissionsAsync(companyId, userId);
        return new DashboardPermissions(
            access.CanViewDashboard,
            access.CanViewBilling,
            access.CanViewPartners,
            access.CanViewCustomers,
            access.CanViewVendors,
            access.CanViewEmployees,
            access.CanViewSales,
            access.CanViewPurchases,
            access.CanViewDistributors,
            access.CanViewStock,
            access.CanViewProfit,
            access.CanViewCashBank);
    }

    public async Task<DashboardData> GetDataAsync(
        int companyId,
        DashboardPermissions permissions,
        string range,
        DateOnly? from,
        DateOnly? to,
        string? bcode)
    {
        if (companyId <= 0)
        {
            throw new ArgumentException("A valid company is required.");
        }
        var (rangeName, rangeFrom, rangeTo) =
            await ResolveRangeAsync(companyId, range, from, to);
        var interval = GetInterval(rangeFrom, rangeTo);
        var access = new DBLayer.Entities.DashboardAccess(
            permissions.CanViewDashboard,
            permissions.CanViewSales || permissions.CanViewPurchases,
            permissions.CanViewPartners,
            permissions.CanViewCustomers,
            permissions.CanViewVendors,
            permissions.CanViewEmployees,
            permissions.CanViewSales,
            permissions.CanViewPurchases,
            permissions.CanViewDistributors,
            permissions.CanViewStock,
            permissions.CanViewProfit,
            permissions.CanViewCashBank);
        var snapshot = await _repository.GetDataAsync(
            companyId,
            rangeFrom,
            rangeTo,
            DateOnly.FromDateTime(DateTime.Today),
            interval,
            access,
            bcode);

        var sales = permissions.CanViewSales;
        var purchases = permissions.CanViewPurchases;
        var profitAllowed = permissions.CanViewProfit;
        var cards = new DashboardCards(
            sales ? snapshot.Kpis.Sales : null,
            purchases ? snapshot.Kpis.Purchases : null,
            profitAllowed ? snapshot.Kpis.Income : null,
            profitAllowed ? snapshot.Kpis.Expenses : null,
            profitAllowed ? snapshot.Kpis.NetProfit : null,
            permissions.CanViewCashBank ? snapshot.Kpis.CashBank : null,
            permissions.CanViewCustomers ? snapshot.Kpis.Receivables : null,
            permissions.CanViewVendors ? snapshot.Kpis.Payables : null);
        var counts = new DashboardCounts(
            permissions.CanViewPartners ? snapshot.Counts.Partners : null,
            permissions.CanViewDistributors ? snapshot.Counts.Distributors : null,
            permissions.CanViewVendors ? snapshot.Counts.Vendors : null,
            permissions.CanViewEmployees ? snapshot.Counts.Employees : null,
            sales ? snapshot.Counts.Sales : null,
            purchases ? snapshot.Counts.Purchases : null);
        var salesPurchase = snapshot.SalesPurchase
            .Select(x => new DashboardSalesPurchase(
                x.PeriodStart, sales ? x.Sales : null, purchases ? x.Purchases : null))
            .ToArray();
        var categorySales = snapshot.CategorySales
            .Select(x => new DashboardCategorySales(x.Category, x.Sales))
            .ToArray();
        var profitTrend = snapshot.ProfitTrend
            .Select(x => new DashboardProfitTrend(x.PeriodStart, x.Income, x.Expense, x.Net))
            .ToArray();
        var bankBalances = snapshot.BankBalances
            .Select(x => new DashboardBankBalance(
                x.AccountId, x.BankName, x.AccountNo, x.Balance, x.DrCr))
            .ToArray();
        var inventory = snapshot.Inventory
            .Select(x => new DashboardInventoryItem(
                x.ItemId, x.Item, x.Unit, x.ClosingQty, x.ReorderLevel,
                x.BelowReorder, x.Valuation, x.PackText, x.ItemType,
                StockStatus(x.ClosingQty, x.ReorderLevel)))
            .ToArray();
        var recentVouchers = snapshot.RecentVouchers
            .Select(x => new DashboardRecentVoucher(
                x.VoucherNo, x.VoucherType, x.VoucherDate, x.Party, x.Amount, x.Status))
            .ToArray();
        var profit = snapshot.Profit is { } p
            ? new DashboardProfit(
                p.Sales, p.OtherIncome, p.CostOfGoodsSold, p.GrossProfit, p.RunningExpenses,
                p.NetProfit, p.OpeningStock, p.Purchases, p.ClosingStock)
            : null;
        var products = (snapshot.Products ?? Array.Empty<DBLayer.Entities.DashboardProductProfit>())
            .Select(x => new DashboardProductProfit(
                x.ItemId, x.Item, x.Unit, x.QtySold, x.Sales, x.Cost, x.Sales - x.Cost,
                x.Sales == 0 ? null : Math.Round((x.Sales - x.Cost) * 100m / x.Sales, 1)))
            .ToArray();

        return new DashboardData(
            cards,
            counts,
            salesPurchase,
            categorySales,
            profitTrend,
            bankBalances,
            inventory,
            recentVouchers,
            interval,
            new DashboardVisibility(
                sales || purchases,
                permissions.CanViewCustomers,
                permissions.CanViewVendors,
                sales,
                purchases,
                permissions.CanViewStock,
                profitAllowed,
                permissions.CanViewCashBank),
            rangeName,
            rangeFrom,
            rangeTo,
            profit,
            products);
    }

    /// <summary>OUT when nothing is left, LOW when at or below the reorder level, otherwise OK.</summary>
    public static string StockStatus(decimal quantity, decimal reorderLevel) =>
        quantity <= 0 ? "OUT" : reorderLevel > 0 && quantity <= reorderLevel ? "LOW" : "OK";

    private async Task<(string Range, DateOnly From, DateOnly To)> ResolveRangeAsync(
        int companyId,
        string range,
        DateOnly? from,
        DateOnly? to)
    {
        var rangeName = range.Trim().ToUpperInvariant();
        var today = DateOnly.FromDateTime(DateTime.Today);

        return rangeName switch
        {
            "TODAY" => (rangeName, today, today),
            "YESTERDAY" => (rangeName, today.AddDays(-1), today.AddDays(-1)),
            "LAST_7_DAYS" => (rangeName, today.AddDays(-6), today),
            "LAST_30_DAYS" => (rangeName, today.AddDays(-29), today),
            "THIS_MONTH" => (rangeName, new DateOnly(today.Year, today.Month, 1), today),
            "THIS_FINANCIAL_YEAR" => await GetFinancialYearRangeAsync(companyId, today),
            "CUSTOM" => ResolveCustomRange(rangeName, from, to),
            _ => throw new ArgumentException("Choose a supported dashboard date range.")
        };
    }

    private async Task<(string Range, DateOnly From, DateOnly To)> GetFinancialYearRangeAsync(
        int companyId,
        DateOnly today)
    {
        var financialYear = await _repository.GetFinancialYearAsync(companyId, today);
        if (financialYear is null)
        {
            throw new DashboardDataUnavailableException(
                "No financial year is configured for the current date.");
        }

        return ("THIS_FINANCIAL_YEAR", financialYear.StartDate, financialYear.EndDate);
    }

    private static (string Range, DateOnly From, DateOnly To) ResolveCustomRange(
        string range,
        DateOnly? from,
        DateOnly? to)
    {
        if (from is null || to is null)
        {
            throw new ArgumentException("Custom date range requires both From and To dates.");
        }
        if (from.Value > to.Value)
        {
            throw new ArgumentException("The start date cannot be after the end date.");
        }

        return (range, from.Value, to.Value);
    }

    private static string GetInterval(DateOnly from, DateOnly to)
    {
        var days = to.DayNumber - from.DayNumber + 1;
        return days <= 31 ? "DAY" : days <= 120 ? "WEEK" : "MONTH";
    }
}

public sealed class DashboardDataUnavailableException : Exception
{
    public DashboardDataUnavailableException(string message) : base(message)
    {
    }
}
