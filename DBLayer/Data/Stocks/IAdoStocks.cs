using DBLayer.Entities;

namespace DBLayer.Data.Stocks;

public interface IAdoStocks
{
    Task<IReadOnlyList<ItemOptionRecord>> ItemOptionsAsync(int companyId);
    Task<IReadOnlyList<StockEntryRecord>> SearchAsync(
        int companyId, DateTime? from, DateTime? to, string? type, string? bcode);
    Task<long> PostAsync(
        int companyId, int userId, DateTime date, string type, string? reason,
        string? remarks, IReadOnlyList<StockEntryLinePostRecord> lines, string? bcode);
}
