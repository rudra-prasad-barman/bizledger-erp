using BizLayer.Helpers;

namespace BranchContext.Tests;

public sealed class PaymentSplitMathTests
{
    [Fact]
    public void Split_acceptance_example_creates_correct_udhar_remainder()
    {
        var result = PaymentSplitMath.Validate(
            10000m,
            new[]
            {
                (4000m, false),
                (3000m, false)
            },
            "Test Customer",
            true);

        Assert.Equal(7000m, result.Paid);
        Assert.Equal(3000m, result.Udhar);
    }

    [Fact]
    public void Overpayment_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => PaymentSplitMath.Validate(
            10000m,
            new[] { (11000m, false) },
            "Test Customer",
            true));
    }

    [Fact]
    public void Walk_in_with_udhar_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => PaymentSplitMath.Validate(
            10000m,
            Array.Empty<(decimal Amount, bool IsUdhar)>(),
            "Cash Customer",
            true));
    }

    [Fact]
    public void Discount_percent_and_amount_are_paired()
    {
        var pair = PaymentSplitMath.DiscountPair(2m, 1100m, 10m, null);
        Assert.Equal(10m, pair.Percent);
        Assert.Equal(220m, pair.Amount);

        var amountPair = PaymentSplitMath.DiscountPair(2m, 1100m, null, 220m);
        Assert.Equal(10m, amountPair.Percent);
        Assert.Equal(220m, amountPair.Amount);
    }

    [Theory]
    [InlineData("100.49", "100")]
    [InlineData("100.50", "101")]
    [InlineData("100.51", "101")]
    public void Grand_total_uses_nearest_whole_rupee(string gross, string grand)
    {
        Assert.Equal(decimal.Parse(grand), PaymentSplitMath.NearestRupee(decimal.Parse(gross)));
    }
}
