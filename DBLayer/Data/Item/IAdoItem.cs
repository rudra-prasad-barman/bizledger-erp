using DBLayer.Entities;

namespace DBLayer.Data.Item;

public interface IAdoItem
{
    Task<IReadOnlyList<ItemCategoryRecord>> CategoriesAsync(int companyId);
    Task<IReadOnlyList<ItemSubcategoryRecord>> SubcategoriesAsync(int companyId);
    Task<IReadOnlyList<ItemOptionRecord>> CategoryOptionsAsync(int companyId, int? selectedId);
    Task<IReadOnlyList<ItemOptionRecord>> SubcategoryOptionsAsync(
        int companyId, int? categoryId, int? selectedId);
    Task SaveCategoryAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task SaveSubcategoryAsync(
        int companyId, int userId, int? id, int categoryId, string name, bool isActive);
    Task<IReadOnlyList<ItemOptionRecord>> ItemOptionsAsync(int companyId, string itemType);
    Task<IReadOnlyList<ProductRawMaterialMapRecord>> ProductRawMaterialMapsAsync(int companyId);
    Task SaveProductRawMaterialMapAsync(
        int companyId, int userId, long? id, int productId, int rawMaterialId, decimal quantityPerUnit);
    Task<IReadOnlyList<CompanyJarStockRecord>> CompanyJarStockAsync(int companyId);
    Task SaveCompanyJarStockAsync(
        int companyId, int userId, int itemId, DateTime date, string direction, decimal quantity, string? remarks);
}
