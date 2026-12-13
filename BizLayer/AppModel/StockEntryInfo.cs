namespace BizLayer.AppModel;

public sealed record StockEntryLineDraft(int ItemId, decimal Quantity, decimal Rate);

public sealed record StockEntryDraft(
    DateTime Date,
    string Type,
    string? Reason,
    string? Remarks,
    IReadOnlyList<StockEntryLineDraft> Lines,
    string? BCode = null);

public sealed record StockEntryLineInfo(
    int ItemId,
    string ItemName,
    string Unit,
    decimal Quantity,
    decimal Rate);

public sealed record StockEntryInfo(
    long Id,
    string Number,
    DateTime Date,
    string Type,
    string? Reason,
    string? Remarks,
    IReadOnlyList<StockEntryLineInfo> Lines);
