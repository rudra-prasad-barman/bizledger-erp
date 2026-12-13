using BizLayer.Helpers;

namespace BranchContext.Tests;

public sealed class ReportConsistencyTests
{
    [Fact]
    public void Acceptance_t8_formula()
    {
        var cogs = ReportConsistency.Cogs(10000m, 50000m, 2000m, 12000m);
        Assert.Equal(50000m, cogs);

        var gross = ReportConsistency.GrossProfit(70000m, 0m, cogs);
        Assert.Equal(20000m, gross);

        var net = ReportConsistency.NetProfit(gross, 500m, 8000m);
        Assert.Equal(12500m, net);
    }

    [Fact]
    public void Cash_and_bank_closing_balances_match_opening_movement_formula()
    {
        Assert.Equal(5000m, ReportConsistency.CashClosing(1000m, 4000m, 0m));
        Assert.Equal(3000m, ReportConsistency.BankClosing(1000m, 3000m, 1000m));
    }
}
