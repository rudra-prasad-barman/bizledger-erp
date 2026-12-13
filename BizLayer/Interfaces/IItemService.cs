using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IItemService
{
    Task<(IReadOnlyList<ItemInfo> Items,int Total,int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length, string? itemType, string? bcode);
    Task<ItemInfo?> GetAsync(int companyId,int itemId,string? itemType = null,string? bcode = null);
    Task<IReadOnlyList<(int Id,string Name)>> TaxOptionsAsync(int companyId);
    Task<IReadOnlyList<ItemCategoryInfo>> CategoriesAsync(int companyId);
    Task<IReadOnlyList<ItemSubcategoryInfo>> SubcategoriesAsync(int companyId);
    Task<IReadOnlyList<ItemOptionInfo>> CategoryOptionsAsync(int companyId, int? selectedId = null);
    Task<IReadOnlyList<ItemOptionInfo>> SubcategoryOptionsAsync(
        int companyId, int? categoryId = null, int? selectedId = null);
    Task SaveCategoryAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task SaveSubcategoryAsync(
        int companyId, int userId, int? id, int categoryId, string name, bool isActive);
    Task<IReadOnlyList<ItemOptionInfo>> ItemOptionsAsync(int companyId, string itemType);
    Task<IReadOnlyList<ProductRawMaterialMapInfo>> ProductRawMaterialMapsAsync(int companyId);
    Task SaveProductRawMaterialMapAsync(
        int companyId, int userId, long? id, int productId, int rawMaterialId, decimal quantityPerUnit);
    Task<IReadOnlyList<CompanyJarStockInfo>> CompanyJarStockAsync(int companyId);
    Task SaveCompanyJarStockAsync(
        int companyId, int userId, int itemId, DateTime date, string direction, decimal quantity, string? remarks);
    Task<int> UpsertAsync(int companyId,int userId,ItemInfo item);
    Task SetOpeningStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode);
    Task AdjustStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode);
    Task<IReadOnlyList<(DateTime Date,string? Voucher,string Type,decimal? InQty,decimal? OutQty,decimal Balance,decimal? Rate)>> StockRegisterAsync(int companyId,int itemId,DateTime from,DateTime to,string? bcode);
}
