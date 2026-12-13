namespace DBLayer.Entities;

public sealed record DashboardAccess(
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

public sealed record DashboardFinancialYear(DateOnly StartDate, DateOnly EndDate);

public sealed record DashboardKpis(
    decimal Sales,
    decimal Purchases,
    decimal Income,
    decimal Expenses,
    decimal NetProfit,
    decimal CashBank,
    decimal Receivables,
    decimal Payables);

public sealed record DashboardCounts(
    long Partners,
    long Distributors,
    long Vendors,
    long Employees,
    long Sales,
    long Purchases);

public sealed record DashboardSalesPurchase(
    DateOnly PeriodStart,
    decimal Sales,
    decimal Purchases);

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

/// <summary>Stock of one item on the as-on date (weighted-average value, same as the P&amp;L closing stock).</summary>
public sealed record DashboardInventoryItem(
    int ItemId,
    string Item,
    string Unit,
    decimal ClosingQty,
    decimal ReorderLevel,
    bool BelowReorder,
    decimal Valuation,
    string? PackText = null,
    string? ItemType = null);

/// <summary>Figures of the trading P&amp;L (fn_rpt_trading_pl) for the period.</summary>
public sealed record DashboardProfitBreakdown(
    decimal Sales,
    decimal OtherIncome,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal RunningExpenses,
    decimal NetProfit,
    decimal OpeningStock,
    decimal Purchases,
    decimal ClosingStock);

/// <summary>Net sales (after returns, without GST) and stock cost of one product in the period.</summary>
public sealed record DashboardProductProfit(
    int ItemId,
    string Item,
    string Unit,
    decimal QtySold,
    decimal Sales,
    decimal Cost);

public sealed record DashboardRecentVoucher(
    string VoucherNo,
    string VoucherType,
    DateOnly VoucherDate,
    string Party,
    decimal Amount,
    string Status);

public sealed record DashboardSnapshot(
    DashboardKpis Kpis,
    DashboardCounts Counts,
    IReadOnlyList<DashboardSalesPurchase> SalesPurchase,
    IReadOnlyList<DashboardCategorySales> CategorySales,
    IReadOnlyList<DashboardProfitTrend> ProfitTrend,
    IReadOnlyList<DashboardBankBalance> BankBalances,
    IReadOnlyList<DashboardInventoryItem> Inventory,
    IReadOnlyList<DashboardRecentVoucher> RecentVouchers,
    DashboardProfitBreakdown? Profit = null,
    IReadOnlyList<DashboardProductProfit>? Products = null);
