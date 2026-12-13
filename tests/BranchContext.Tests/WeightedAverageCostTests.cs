using BizLayer.Helpers;

namespace BranchContext.Tests;

public sealed class WeightedAverageCostTests
{
    [Fact]
    public void Acceptance_average_cost_example()
    {
        var first = WeightedAverageCost.Receive(0m, 0m, 100m, 40m);
        Assert.Equal(40m, first.Average);

        var second = WeightedAverageCost.Receive(100m, first.Average, 100m, 50m);
        Assert.Equal(45m, second.Average);

        var issue = WeightedAverageCost.Issue(50m, second.Average);
        Assert.Equal(2250m, issue.CostValue);

        Assert.Equal(6750m, 150m * second.Average);
    }

    [Fact]
    public void Sale_return_reenters_at_original_average_cost()
    {
        var saleCost = WeightedAverageCost.Issue(50m, 45m).CostValue / 50m;
        var receive = WeightedAverageCost.Receive(150m, 45m, 10m, saleCost);
        Assert.Equal(45m, receive.Average);
        Assert.Equal(7200m, 160m * receive.Average);
    }

    [Fact]
    public void Issue_rejects_negative_quantity_instead_of_creating_negative_stock()
    {
        Assert.Throws<ArgumentException>(() =>
            WeightedAverageCost.Issue(-1m, 45m));
    }
}
