namespace BizLayer.Helpers;

public static class Step3Money
{
    public static decimal Round2(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal Round3(decimal value) =>
        decimal.Round(value, 3, MidpointRounding.AwayFromZero);
}
