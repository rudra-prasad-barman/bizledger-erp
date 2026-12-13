using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IStockEntryService
{
    Task<IReadOnlyList<ItemOptionInfo>> ItemOptionsAsync(int companyId);
    Task<IReadOnlyList<StockEntryInfo>> SearchAsync(
        int companyId, DateTime? from, DateTime? to, string? type, string? bcode);
    Task<long> PostAsync(int companyId, int userId, StockEntryDraft draft);
}
