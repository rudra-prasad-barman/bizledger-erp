using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Data.Stocks;

namespace BizLayer.Services;

public sealed class StockEntryService : IStockEntryService
{
    private readonly IAdoStocks _ado;

    public StockEntryService(IAdoStocks ado)
    {
        _ado = ado;
    }

    public async Task<IReadOnlyList<ItemOptionInfo>> ItemOptionsAsync(int companyId) =>
        (await _ado.ItemOptionsAsync(companyId))
            .Select(item => new ItemOptionInfo(item.Id, item.Name)).ToArray();

    public async Task<IReadOnlyList<StockEntryInfo>> SearchAsync(
        int companyId, DateTime? from, DateTime? to, string? type, string? bcode)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
        {
            throw new ArgumentException("The start date must be on or before the end date.");
        }

        var normalizedType = NormalizeType(type, allowEmpty: true);
        return (await _ado.SearchAsync(companyId, from?.Date, to?.Date, normalizedType, bcode))
            .Select(entry => new StockEntryInfo(
                entry.Id, entry.Number, entry.Date, entry.Type, entry.Reason, entry.Remarks,
                entry.Lines.Select(line => new StockEntryLineInfo(
                    line.ItemId, line.ItemName, line.Unit, line.Quantity, line.Rate)).ToArray()))
            .ToArray();
    }

    public Task<long> PostAsync(int companyId, int userId, StockEntryDraft draft)
    {
        var type = NormalizeType(draft.Type, allowEmpty: false);
        if (draft.Date == default)
        {
            throw new ArgumentException("Select a stock entry date.");
        }
        if (draft.Lines is null || draft.Lines.Count == 0)
        {
            throw new ArgumentException("Add at least one stock line.");
        }
        if (draft.Lines.Any(line => line.ItemId <= 0))
        {
            throw new ArgumentException("Select an item for every stock line.");
        }
        if (draft.Lines.Select(line => line.ItemId).Distinct().Count() != draft.Lines.Count)
        {
            throw new ArgumentException("An item can appear only once in a stock entry.");
        }
        if (draft.Lines.Any(line => line.Quantity <= 0 || line.Quantity != decimal.Round(line.Quantity, 3)))
        {
            throw new ArgumentException("Each quantity must be positive and have at most three decimal places.");
        }
        if (draft.Lines.Any(line => line.Rate < 0 || line.Rate != decimal.Round(line.Rate, 2)))
        {
            throw new ArgumentException("Each rate must be non-negative and have at most two decimal places.");
        }
        if (draft.Reason?.Length > 100)
        {
            throw new ArgumentException("Reason cannot exceed 100 characters.");
        }

        var normalized = draft with
        {
            Type = type,
            Date = draft.Date.Date,
            Reason = NormalizeOptional(draft.Reason),
            Remarks = NormalizeOptional(draft.Remarks),
            Lines = draft.Lines.ToArray()
        };
        return _ado.PostAsync(
            companyId, userId, normalized.Date, normalized.Type, normalized.Reason,
            normalized.Remarks, normalized.Lines.Select(line =>
                new DBLayer.Entities.StockEntryLinePostRecord(line.ItemId, line.Quantity, line.Rate)).ToArray(),
            normalized.BCode);
    }

    private static string NormalizeType(string? type, bool allowEmpty)
    {
        var normalized = type?.Trim().ToUpperInvariant();
        if (allowEmpty && string.IsNullOrEmpty(normalized))
        {
            return "";
        }
        return normalized is "IN" or "OUT"
            ? normalized
            : throw new ArgumentException("Select IN or OUT for the stock entry.");
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
