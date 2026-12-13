namespace DBLayer.Entities;

public sealed record StockEntryLineRecord(
    int ItemId,
    string ItemName,
    string Unit,
    decimal Quantity,
    decimal Rate);

public sealed record StockEntryLinePostRecord(int ItemId, decimal Quantity, decimal Rate);

public sealed record StockEntryRecord(
    long Id,
    string Number,
    DateTime Date,
    string Type,
    string? Reason,
    string? Remarks,
    IReadOnlyList<StockEntryLineRecord> Lines);
