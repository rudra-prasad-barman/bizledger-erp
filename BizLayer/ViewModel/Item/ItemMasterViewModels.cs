using BizLayer.AppModel;

namespace BizLayer.ViewModel.Item;

public sealed class CategoryMasterViewModel
{
    public IReadOnlyList<ItemCategoryInfo> Items { get; init; } = [];
}

public sealed class SubcategoryMasterViewModel
{
    public IReadOnlyList<ItemCategoryInfo> Categories { get; init; } = [];
    public IReadOnlyList<ItemSubcategoryInfo> Items { get; init; } = [];
}

public sealed class ProductRawMaterialMapViewModel
{
    public IReadOnlyList<ItemOptionInfo> Products { get; init; } = [];
    public IReadOnlyList<ItemOptionInfo> RawMaterials { get; init; } = [];
    public IReadOnlyList<ProductRawMaterialMapInfo> Items { get; init; } = [];
}

public sealed class CompanyJarStockViewModel
{
    public IReadOnlyList<ItemOptionInfo> Items { get; init; } = [];
    public IReadOnlyList<CompanyJarStockInfo> Transactions { get; init; } = [];
}
