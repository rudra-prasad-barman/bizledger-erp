namespace BizLayer.AppModel;

public sealed record DashboardPermissions(
    bool CanViewDashboard,
    bool CanViewBilling,
    bool CanViewPartners,
    bool CanViewCustomers,
    bool CanViewVendors,
    bool CanViewEmployees,
    bool CanViewSales = false,
    bool CanViewPurchases = false,
    bool CanViewDistributors = false,
    bool CanViewStock = false,
    bool CanViewProfit = false,
    bool CanViewCashBank = false);

/// <summary>Which dashboard sections the user may see (from unlocked, permitted menus).</summary>
public sealed record DashboardVisibility(
    bool ShowSalesPurchases,
    bool ShowReceivables,
    bool ShowPayables,
    bool ShowSales = false,
    bool ShowPurchases = false,
    bool ShowStock = false,
    bool ShowProfit = false,
    bool ShowCashBank = false);

public sealed record DashboardCards(
    decimal? Sales,
    decimal? Purchases,
    decimal? Income,
    decimal? Expenses,
    decimal? NetProfit,
    decimal? CashBank,
    decimal? Receivables,
    decimal? Payables);

public sealed record DashboardCounts(
    long? Partners,
    long? Distributors,
    long? Vendors,
    long? Employees,
    long? Sales,
    long? Purchases);

public sealed record DashboardSalesPurchase(
    DateOnly PeriodStart,
    decimal? Sales,
    decimal? Purchases);

public sealed record DashboardCategorySales(
    string Category,
    decimal Sales);

public sealed record DashboardProfitTrend(
    DateOnly PeriodStart,
    decimal Income,
    decimal Expense,
    decimal Net);

public sealed record DashboardBankBalance(
    int AccountId,
    string BankName,
    string? AccountNo,
    decimal Balance,
    string DrCr);

/// <summary>Stock of one item. Status: OUT (nothing left), LOW (at or below reorder level) or OK.</summary>
public sealed record DashboardInventoryItem(
    int ItemId,
    string Item,
    string Unit,
    decimal ClosingQty,
    decimal ReorderLevel,
    bool BelowReorder,
    decimal Valuation,
    string? PackText = null,
    string? ItemType = null,
    string Status = "OK");

/// <summary>Plain-language profit and loss for the period (same figures as the P&amp;L report).</summary>
public sealed record DashboardProfit(
    decimal Sales,
    decimal OtherIncome,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal RunningExpenses,
    decimal NetProfit,
    decimal OpeningStock,
    decimal Purchases,
    decimal ClosingStock);

/// <summary>Profit on one product: net sales without GST minus the stock cost of what was sold.</summary>
public sealed record DashboardProductProfit(
    int ItemId,
    string Item,
    string Unit,
    decimal QtySold,
    decimal Sales,
    decimal Cost,
    decimal Profit,
    decimal? MarginPercent);

public sealed record DashboardRecentVoucher(
    string VoucherNo,
    string VoucherType,
    DateOnly VoucherDate,
    string Party,
    decimal Amount,
    string Status);

public sealed record DashboardData(
    DashboardCards Cards,
    DashboardCounts Counts,
    IReadOnlyList<DashboardSalesPurchase> SalesPurchase,
    IReadOnlyList<DashboardCategorySales> CategorySales,
    IReadOnlyList<DashboardProfitTrend> ProfitTrend,
    IReadOnlyList<DashboardBankBalance> BankBalances,
    IReadOnlyList<DashboardInventoryItem> Inventory,
    IReadOnlyList<DashboardRecentVoucher> RecentVouchers,
    string Interval,
    DashboardVisibility Visibility,
    string Range,
    DateOnly From,
    DateOnly To,
    DashboardProfit? Profit = null,
    IReadOnlyList<DashboardProductProfit>? Products = null);
