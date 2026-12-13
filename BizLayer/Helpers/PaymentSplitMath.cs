namespace BizLayer.Helpers;

public sealed record PaymentSplitValidation(decimal Paid, decimal Udhar);

public static class PaymentSplitMath
{
    public static decimal Round2(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal NearestRupee(decimal gross) =>
        decimal.Round(gross, 0, MidpointRounding.AwayFromZero);

    public static (decimal Percent, decimal Amount) DiscountPair(
        decimal quantity,
        decimal rate,
        decimal? percent,
        decimal? amount)
    {
        var lineValue = Round2(quantity * rate);
        if (lineValue < 0)
        {
            throw new ArgumentException("Discount cannot use a negative line value.");
        }

        decimal normalizedAmount;
        decimal normalizedPercent;
        if (percent is decimal enteredPercent)
        {
            if (enteredPercent < 0 || enteredPercent > 100)
            {
                throw new ArgumentException("Discount percent must be between 0 and 100.");
            }
            normalizedPercent = Round2(enteredPercent);
            normalizedAmount = Round2(lineValue * normalizedPercent / 100m);
        }
        else
        {
            normalizedAmount = Round2(amount ?? 0m);
            normalizedPercent = lineValue == 0
                ? 0m
                : Round2(normalizedAmount * 100m / lineValue);
        }

        if (normalizedAmount < 0 || normalizedAmount > lineValue)
        {
            throw new ArgumentException("Discount cannot exceed quantity multiplied by rate.");
        }
        return (normalizedPercent, normalizedAmount);
    }

    public static PaymentSplitValidation Validate(
        decimal billTotal,
        IReadOnlyCollection<(decimal Amount, bool IsUdhar)> splits,
        string? partyName,
        bool isSale)
    {
        var total = Round2(billTotal);
        var paid = Round2(splits
            .Where(split => !split.IsUdhar)
            .Sum(split => split.Amount));
        var udhar = Round2(splits
            .Where(split => split.IsUdhar)
            .Sum(split => split.Amount));

        if (splits.Any(split => split.Amount < 0 || split.Amount != Round2(split.Amount)))
        {
            throw new ArgumentException("Paid amounts must be zero or positive and limited to two decimal places.");
        }
        if (paid + udhar > total)
        {
            throw new ArgumentException("Payment splits exceed the bill total.");
        }
        var remainder = Round2(total - paid);
        if (remainder > 0 &&
            (string.IsNullOrWhiteSpace(partyName) ||
             partyName.Contains("Cash Customer", StringComparison.OrdinalIgnoreCase) ||
             partyName.Equals("Walk-in", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("A real customer or vendor is required when Udhar is greater than zero.");
        }
        return new PaymentSplitValidation(paid, remainder);
    }
}
