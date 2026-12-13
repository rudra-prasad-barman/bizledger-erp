using BizLayer.Interfaces;
using BizLayer.AppModel;
using DBLayer.Data.Item;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class ItemService : IItemService
{
    private readonly ItemRepository _repository;
    private readonly IAdoItem _ado;

    public ItemService(ItemRepository repository, IAdoItem ado)
    {
        _repository = repository;
        _ado = ado;
    }

    public async Task<(IReadOnlyList<ItemInfo> Items,int Total,int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length, string? itemType, string? bcode)
    {
        var type = string.IsNullOrWhiteSpace(itemType) ? null : NormalizeItemType(itemType);
        var result = await _repository.SearchAsync(companyId, search, start, length, type, bcode);
        return (result.Items.Select(Map).ToArray(), result.Total, result.Filtered);
    }

    public async Task<ItemInfo?> GetAsync(int companyId,int itemId, string? itemType = null,string? bcode = null)
    {
        var item=await _repository.GetAsync(companyId,itemId,
            string.IsNullOrWhiteSpace(itemType) ? null : NormalizeItemType(itemType), bcode);
        if (item is null)
        {
            return null;
        }
        var packs = await _repository.GetUnitPacksAsync(companyId, itemId);
        return Map(item, packs);
    }

    public Task<IReadOnlyList<(int Id,string Name)>> TaxOptionsAsync(int companyId)=>_repository.TaxOptionsAsync(companyId);

    public async Task<IReadOnlyList<ItemCategoryInfo>> CategoriesAsync(int companyId) =>
        (await _ado.CategoriesAsync(companyId))
            .Select(item => new ItemCategoryInfo(item.Id, item.Name, item.IsActive)).ToArray();

    public async Task<IReadOnlyList<ItemSubcategoryInfo>> SubcategoriesAsync(int companyId) =>
        (await _ado.SubcategoriesAsync(companyId))
            .Select(item => new ItemSubcategoryInfo(
                item.Id, item.CategoryId, item.CategoryName, item.Name, item.IsActive)).ToArray();

    public async Task<IReadOnlyList<ItemOptionInfo>> CategoryOptionsAsync(int companyId, int? selectedId = null) =>
        (await _ado.CategoryOptionsAsync(companyId, selectedId))
            .Select(item => new ItemOptionInfo(item.Id, item.Name)).ToArray();

    public async Task<IReadOnlyList<ItemOptionInfo>> SubcategoryOptionsAsync(
        int companyId, int? categoryId = null, int? selectedId = null) =>
        (await _ado.SubcategoryOptionsAsync(companyId, categoryId, selectedId))
            .Select(item => new ItemOptionInfo(item.Id, item.Name)).ToArray();

    public Task SaveCategoryAsync(int companyId, int userId, int? id, string name, bool isActive)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid category to update.", nameof(id));
        }

        return _ado.SaveCategoryAsync(
            companyId, userId, id, RequiredName(name, 100, nameof(name)), isActive);
    }

    public Task SaveSubcategoryAsync(
        int companyId, int userId, int? id, int categoryId, string name, bool isActive)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid subcategory to update.", nameof(id));
        }
        if (categoryId <= 0)
        {
            throw new ArgumentException("Select a category.", nameof(categoryId));
        }

        return _ado.SaveSubcategoryAsync(
            companyId, userId, id, categoryId, RequiredName(name, 100, nameof(name)), isActive);
    }

    public async Task<IReadOnlyList<ItemOptionInfo>> ItemOptionsAsync(int companyId, string itemType) =>
        (await _ado.ItemOptionsAsync(companyId, NormalizeItemType(itemType)))
            .Select(item => new ItemOptionInfo(item.Id, item.Name)).ToArray();

    public async Task<IReadOnlyList<ProductRawMaterialMapInfo>> ProductRawMaterialMapsAsync(int companyId) =>
        (await _ado.ProductRawMaterialMapsAsync(companyId))
            .Select(item => new ProductRawMaterialMapInfo(
                item.Id, item.ProductId, item.ProductName, item.RawMaterialId,
                item.RawMaterialName, item.QuantityPerUnit)).ToArray();

    public Task SaveProductRawMaterialMapAsync(
        int companyId, int userId, long? id, int productId, int rawMaterialId, decimal quantityPerUnit)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid mapping to update.", nameof(id));
        }
        if (productId <= 0 || rawMaterialId <= 0 || productId == rawMaterialId)
        {
            throw new ArgumentException("Select a product and a different raw material.");
        }
        if (quantityPerUnit <= 0)
        {
            throw new ArgumentException("Quantity per product unit must be positive.");
        }

        return _ado.SaveProductRawMaterialMapAsync(
            companyId, userId, id, productId, rawMaterialId, quantityPerUnit);
    }

    public async Task<IReadOnlyList<CompanyJarStockInfo>> CompanyJarStockAsync(int companyId) =>
        (await _ado.CompanyJarStockAsync(companyId))
            .Select(item => new CompanyJarStockInfo(
                item.Id, item.ItemId, item.ItemName, item.Date, item.QuantityIn,
                item.QuantityOut, item.Balance, item.Remarks)).ToArray();

    public Task SaveCompanyJarStockAsync(
        int companyId, int userId, int itemId, DateTime date, string direction, decimal quantity, string? remarks)
    {
        if (itemId <= 0)
        {
            throw new ArgumentException("Select an item.");
        }
        var normalizedDirection = direction?.Trim().ToUpperInvariant();
        if (normalizedDirection is not ("IN" or "OUT"))
        {
            throw new ArgumentException("Select whether the jar stock is coming in or going out.");
        }
        if (quantity <= 0)
        {
            throw new ArgumentException("Quantity must be positive.");
        }
        if (quantity != decimal.Round(quantity, 3))
        {
            throw new ArgumentException("Quantity can have at most three decimal places.");
        }

        return _ado.SaveCompanyJarStockAsync(
            companyId, userId, itemId, date, normalizedDirection, quantity, NormalizeOptional(remarks));
    }

    public async Task<int> UpsertAsync(int companyId,int userId,ItemInfo item)
    {
        if(string.IsNullOrWhiteSpace(item.Name))throw new ArgumentException("Item name is required.");
        if(string.IsNullOrWhiteSpace(item.PrimaryUnit))throw new ArgumentException("Primary unit is required.");
        if(string.IsNullOrWhiteSpace(item.Hsn))throw new ArgumentException("HSN/SAC is required.");
        var taxability = NormalizeTaxability(item.Taxability);
        var taxRateId = item.TaxRateId;
        if (taxability == "TAXABLE" && !taxRateId.HasValue)
        {
            throw new ArgumentException("GST Rate is required for taxable items.");
        }
        if (taxability != "TAXABLE")
        {
            taxRateId = null;
        }
        if(item.PurchaseRate<0||item.SaleRate<0)throw new ArgumentException("Prices cannot be negative.");
        if(item.OpeningStock<0||item.ReorderLevel<0)throw new ArgumentException("Stock levels cannot be negative.");
        if(item.ConversionFactor is <=0)throw new ArgumentException("Conversion factor must be positive.");
        var primaryUnit = item.PrimaryUnit.Trim();
        var secondaryUnit = NormalizeOptional(item.SecondaryUnit);
        if (secondaryUnit is not null && item.ConversionFactor is null)
        {
            throw new ArgumentException("Enter the alternate-unit conversion before saving.");
        }
        var purchaseRateUnit = NormalizeOptional(item.PurchaseRateUnit) ?? primaryUnit;
        var saleRateUnit = NormalizeOptional(item.SaleRateUnit) ?? item.PrimaryUnit.Trim();
        var purchaseUsesSecondaryUnit = string.Equals(
            purchaseRateUnit, secondaryUnit, StringComparison.Ordinal);
        var saleUsesPrimaryUnit = string.Equals(
            saleRateUnit, primaryUnit, StringComparison.Ordinal);
        var saleUsesSecondaryUnit = string.Equals(
            saleRateUnit, secondaryUnit, StringComparison.Ordinal);
        var purchaseUsesPrimaryUnit = string.Equals(
            purchaseRateUnit, primaryUnit, StringComparison.Ordinal);
        if (!purchaseUsesPrimaryUnit && !purchaseUsesSecondaryUnit)
        {
            throw new ArgumentException("Purchase unit must match the stock or alternate unit.");
        }
        if (!saleUsesPrimaryUnit && !saleUsesSecondaryUnit)
        {
            throw new ArgumentException("Selling price unit must match one of the item's conversion units.");
        }
        var conversionFactor = item.ConversionFactor ?? 1m;
        var openingStock = purchaseUsesSecondaryUnit
            ? item.OpeningStock / conversionFactor
            : item.OpeningStock;
        var openingRate = purchaseUsesSecondaryUnit
            ? item.PurchaseRate * conversionFactor
            : item.PurchaseRate;
        if(item.CategoryId is <= 0)throw new ArgumentException("Select a valid category.", nameof(item.CategoryId));
        if(item.SubcategoryId is <= 0)throw new ArgumentException("Select a valid subcategory.", nameof(item.SubcategoryId));
        if(item.SubcategoryId.HasValue && !item.CategoryId.HasValue)
            throw new ArgumentException("A subcategory requires a category.", nameof(item.SubcategoryId));
        if (item.SubcategoryId.HasValue)
        {
            var options = await _ado.SubcategoryOptionsAsync(companyId, item.CategoryId, item.SubcategoryId);
            if (!options.Any(option => option.Id == item.SubcategoryId.Value))
            {
                throw new ArgumentException("The selected subcategory does not belong to the selected category.");
            }
        }

        var itemType = NormalizeItemType(item.ItemType);
        var itemId = await _repository.UpsertAsync(companyId,userId,new ItemEntity(
            item.ItemId,item.Name.Trim(),item.Description,item.Category,item.Hsn,primaryUnit,
            secondaryUnit,item.ConversionFactor,taxRateId,item.TaxLabel,item.PurchaseRate,
            item.SaleRate,openingStock,item.ReorderLevel,item.IsActive,item.CurrentStock,
            itemType,item.CategoryId,item.SubcategoryId,item.Alias,openingRate,taxability,
            saleRateUnit,purchaseRateUnit));
        await SaveUnitPacksAsync(companyId, itemId, item);
        return itemId;
    }
    public Task SetOpeningStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode)
    {
        if(qty<0)throw new ArgumentException("Opening stock cannot be negative.");
        return _repository.SetOpeningStockAsync(companyId,userId,itemId,date,qty,rate,bcode);
    }
    public Task AdjustStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode)
    {
        if(qty==0)throw new ArgumentException("Adjustment quantity cannot be zero.");
        return _repository.AdjustStockAsync(companyId,userId,itemId,date,qty,rate,bcode);
    }
    public Task<IReadOnlyList<(DateTime Date,string? Voucher,string Type,decimal? InQty,decimal? OutQty,decimal Balance,decimal? Rate)>> StockRegisterAsync(
        int companyId,int itemId,DateTime from,DateTime to,string? bcode)=>_repository.StockRegisterAsync(companyId,itemId,from,to,bcode);
    private static ItemInfo Map(ItemEntity x)=>new(
        x.ItemId,x.Name,x.Description,x.Category,x.Hsn,x.PrimaryUnit,x.SecondaryUnit,x.ConversionFactor,
        x.TaxRateId,x.TaxLabel,x.PurchaseRate,x.SaleRate,x.OpeningStock,x.ReorderLevel,x.IsActive,x.CurrentStock,
        x.ItemType,x.CategoryId,x.SubcategoryId,x.Alias,x.OpeningRate,
        x.Taxability == "NIL" ? "NIL_RATED" : x.Taxability,x.SaleRateUnit,x.PurchaseRateUnit);

    private static ItemInfo Map(
        ItemEntity x,
        IReadOnlyList<DBLayer.Entities.ItemUnitPackRecord> packs) =>
        Map(x) with
        {
            UnitPacks = packs.Select(pack => new ItemUnitPackInfo(
                pack.UnitId, pack.UnitSymbol, pack.BaseQty, pack.SortRank,
                pack.DecimalPlaces, pack.IsDefaultSaleUnit, pack.IsDefaultPurchaseUnit)).ToList()
        };

    private async Task SaveUnitPacksAsync(int companyId, int itemId, ItemInfo item)
    {
        var packs = item.UnitPacks;
        if (packs is null || packs.Count == 0)
        {
            // The plain Create/Edit form sends no pack table: make sure billing has the base unit.
            await _repository.EnsureDefaultUnitPacksAsync(companyId, itemId);
            return;
        }

        var basePacks = packs.Where(pack => pack.BaseQty == 1m).ToList();
        if (basePacks.Count != 1)
        {
            throw new ArgumentException("Exactly one base-unit row with base quantity 1 is required.");
        }
        if (packs.Any(pack => pack.UnitId <= 0 || pack.BaseQty <= 0))
        {
            throw new ArgumentException("Every unit pack must have an active unit and a positive base quantity.");
        }
        var sorted = packs
            .Where(pack => pack.BaseQty > 1m)
            .OrderBy(pack => pack.BaseQty)
            .ToList();
        if (sorted.Select(pack => pack.BaseQty).Distinct().Count() != sorted.Count)
        {
            throw new ArgumentException("Pack base quantities must be distinct.");
        }

        await _repository.SaveUnitPacksAsync(
            companyId,
            itemId,
            packs.Select(pack => new DBLayer.Entities.ItemUnitPackRecord(
                pack.UnitId, pack.UnitSymbol, pack.BaseQty, pack.SortRank,
                pack.DecimalPlaces, pack.IsDefaultSaleUnit, pack.IsDefaultPurchaseUnit)).ToArray());
    }

    private static string NormalizeItemType(string? itemType)
    {
        var normalized = itemType?.Trim().ToUpperInvariant();
        return normalized is "PRODUCT" or "RAW_MATERIAL"
            ? normalized
            : throw new ArgumentException("Select Product or Raw Material.", nameof(itemType));
    }

    private static string NormalizeTaxability(string? taxability)
    {
        var normalized = taxability?.Trim().ToUpperInvariant();
        return normalized switch
        {
            "TAXABLE" => "TAXABLE",
            "EXEMPT" => "EXEMPT",
            "NIL" or "NIL_RATED" => "NIL",
            "NON_GST" => "NON_GST",
            _ => throw new ArgumentException("Select a valid taxability.")
        };
    }

    private static string RequiredName(string? value, int maxLength, string parameterName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            throw new ArgumentException("A name is required.", parameterName);
        }
        if (normalized.Length > maxLength)
        {
            throw new ArgumentException($"The name cannot exceed {maxLength} characters.", parameterName);
        }
        return normalized;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
