using BizLayer.AppModel;
using BizLayer.Helpers;

namespace BranchContext.Tests;

public sealed class UnitPackFormatterTests
{
    private static IReadOnlyList<ItemUnitPackInfo> Packs => new[]
    {
        new ItemUnitPackInfo(1, "kg", 1m, 1, 3, true, true),
        new ItemUnitPackInfo(2, "bag", 25m, 20, 0, false, false),
        new ItemUnitPackInfo(3, "basta", 100m, 30, 0, false, false)
    };

    [Theory]
    [InlineData("174", "1 basta, 2 bag, 24 kg")]
    [InlineData("100", "1 basta")]
    [InlineData("25", "1 bag")]
    [InlineData("24", "24 kg")]
    [InlineData("0", "0 kg")]
    [InlineData("-25", "-1 bag")]
    public void Format_acceptance_examples(string baseQty, string expected)
    {
        Assert.Equal(expected, UnitPackFormatter.Format(Packs, decimal.Parse(baseQty)));
    }

    [Fact]
    public void Mixed_quantities_convert_to_exact_base_quantity()
    {
        var total = 1m * 100m + 2m * 25m + 24m;
        Assert.Equal(174m, UnitPackFormatter.RoundBaseQty(total));
    }

    [Fact]
    public void Bag_rate_converts_exactly_to_base_rate()
    {
        var baseQty = UnitPackFormatter.ToBaseQty(Packs, 2, 2m);
        var rateBase = 1100m / 25m;
        Assert.Equal(50m, baseQty);
        Assert.Equal(44m, decimal.Round(rateBase, 4, MidpointRounding.AwayFromZero));
        Assert.Equal(2200m, decimal.Round(baseQty * rateBase, 2, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void Fractional_base_quantity_is_supported()
    {
        Assert.Equal("12.500 kg", UnitPackFormatter.Format(Packs, 12.5m));
    }
}
