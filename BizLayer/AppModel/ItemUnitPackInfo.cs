namespace BizLayer.AppModel;

public sealed record ItemUnitPackInfo(
    int UnitId,
    string UnitSymbol,
    decimal BaseQty,
    int SortRank,
    short DecimalPlaces,
    bool IsDefaultSaleUnit,
    bool IsDefaultPurchaseUnit);
