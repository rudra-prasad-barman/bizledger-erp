namespace BizLayer.Helpers;

public static class WeightedAverageCost
{
    public static decimal Round4(decimal value) =>
        decimal.Round(value, 4, MidpointRounding.AwayFromZero);

    public static (decimal Average, decimal CostValue) Receive(
        decimal oldQuantity,
        decimal oldAverage,
        decimal receivedQuantity,
        decimal receivedCost)
    {
        if (oldQuantity < 0 || receivedQuantity <= 0 ||
            oldAverage < 0 || receivedCost < 0)
        {
            throw new ArgumentException("Stock receipt quantities and costs must be valid.");
        }
        var average = oldQuantity <= 0
            ? Round4(receivedCost)
            : Round4(
                ((oldQuantity * oldAverage) + (receivedQuantity * receivedCost)) /
                (oldQuantity + receivedQuantity));
        return (average, Round4(receivedQuantity * average));
    }

    public static (decimal RemainingQuantity, decimal Average, decimal CostValue) Issue(
        decimal quantity,
        decimal average)
    {
        if (quantity < 0)
        {
            throw new ArgumentException("Issue quantity cannot be negative.");
        }
        return (quantity, average, Round4(quantity * average));
    }
}
