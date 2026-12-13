namespace DBLayer.Entities;

public sealed record ItemUnitPackRecord(
    int UnitId,
    string UnitSymbol,
    decimal BaseQty,
    int SortRank,
    short DecimalPlaces,
    bool IsDefaultSaleUnit,
    bool IsDefaultPurchaseUnit);

public sealed record ItemCategoryRecord(int Id, string Name, bool IsActive);

public sealed record ItemSubcategoryRecord(
    int Id,
    int CategoryId,
    string CategoryName,
    string Name,
    bool IsActive);

public sealed record ItemOptionRecord(int Id, string Name);

public sealed record ProductRawMaterialMapRecord(
    long Id,
    int ProductId,
    string ProductName,
    int RawMaterialId,
    string RawMaterialName,
    decimal QuantityPerUnit);

public sealed record CompanyJarStockRecord(
    long Id,
    int ItemId,
    string ItemName,
    DateTime Date,
    decimal QuantityIn,
    decimal QuantityOut,
    decimal Balance,
    string? Remarks);
