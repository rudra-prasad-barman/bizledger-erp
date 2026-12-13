namespace BizLayer.Helpers;

public static class ReportConsistency
{
    public static decimal Round2(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal Cogs(
        decimal openingStock,
        decimal purchases,
        decimal directExpenses,
        decimal closingStock) =>
        Round2(openingStock + purchases + directExpenses - closingStock);

    public static decimal GrossProfit(
        decimal sales,
        decimal directIncome,
        decimal cogs) =>
        Round2(sales + directIncome - cogs);

    public static decimal NetProfit(
        decimal grossProfit,
        decimal indirectIncome,
        decimal indirectExpenses) =>
        Round2(grossProfit + indirectIncome - indirectExpenses);

    public static decimal CashClosing(
        decimal opening,
        decimal receipts,
        decimal payments) =>
        Round2(opening + receipts - payments);

    public static decimal BankClosing(
        decimal opening,
        decimal deposits,
        decimal withdrawals) =>
        Round2(opening + deposits - withdrawals);
}
