using BizLayer.AppModel;

namespace BizLayer.Helpers;

public static class UnitPackFormatter
{
    public static decimal ToBaseQty(
        IReadOnlyList<ItemUnitPackInfo> packs,
        int unitId,
        decimal quantity)
    {
        var pack = packs.FirstOrDefault(x => x.UnitId == unitId);
        if (pack is null)
        {
            throw new ArgumentException("The selected unit is not configured for this item.");
        }
        if (pack.BaseQty <= 0 || quantity < 0)
        {
            throw new ArgumentException("The unit quantity must be zero or positive.");
        }
        return decimal.Round(quantity * pack.BaseQty, 3, MidpointRounding.AwayFromZero);
    }

    public static decimal RoundBaseQty(decimal baseQty) =>
        decimal.Round(baseQty, 3, MidpointRounding.AwayFromZero);

    public static string Format(
        IReadOnlyList<ItemUnitPackInfo> packs,
        decimal baseQty)
    {
        if (packs.Count == 0)
        {
            return $"0";
        }

        var basePack = packs
            .Where(x => x.BaseQty == 1m)
            .OrderBy(x => x.SortRank)
            .FirstOrDefault();
        if (basePack is null)
        {
            throw new ArgumentException("The item has no base-unit pack.");
        }

        var sign = baseQty < 0 ? "-" : "";
        var remaining = Math.Abs(baseQty);
        var parts = new List<string>();

        foreach (var pack in packs
                     .Where(x => x.BaseQty > 1m)
                     .OrderByDescending(x => x.BaseQty)
                     .ThenBy(x => x.SortRank))
        {
            var count = Math.Floor(remaining / pack.BaseQty);
            if (count <= 0)
            {
                continue;
            }

            parts.Add($"{count.ToString("0")} {pack.UnitSymbol}");
            remaining -= count * pack.BaseQty;
        }

        if (parts.Count == 0 || remaining > 0)
        {
            var places = basePack.DecimalPlaces;
            var remainderText = remaining == Math.Truncate(remaining)
                ? remaining.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                : remaining.ToString(
                    places == 0 ? "0" : "0." + new string('0', places),
                    System.Globalization.CultureInfo.InvariantCulture);
            parts.Add($"{remainderText} {basePack.UnitSymbol}");
        }

        if (baseQty == 0)
        {
            return $"0 {basePack.UnitSymbol}";
        }

        return sign + string.Join(", ", parts);
    }
}
