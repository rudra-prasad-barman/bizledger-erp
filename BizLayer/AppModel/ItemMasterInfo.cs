namespace BizLayer.AppModel;

public sealed record ItemCategoryInfo(int Id, string Name, bool IsActive);

public sealed record ItemSubcategoryInfo(
    int Id,
    int CategoryId,
    string CategoryName,
    string Name,
    bool IsActive);

public sealed record ItemOptionInfo(int Id, string Name);

public sealed record ProductRawMaterialMapInfo(
    long Id,
    int ProductId,
    string ProductName,
    int RawMaterialId,
    string RawMaterialName,
    decimal QuantityPerUnit);

public sealed record CompanyJarStockInfo(
    long Id,
    int ItemId,
    string ItemName,
    DateTime Date,
    decimal QuantityIn,
    decimal QuantityOut,
    decimal Balance,
    string? Remarks);
