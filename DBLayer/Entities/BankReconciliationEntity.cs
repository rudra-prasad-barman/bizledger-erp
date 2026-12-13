namespace DBLayer.Entities;

public sealed record BankOption(int Id, string Name, int LedgerId);

public sealed record BankBookEntry(
    long TransactionId,
    DateTime Date,
    string VoucherNo,
    string Side,
    decimal Amount,
    string? Narration);

public sealed record BankStatementLine(
    long Id,
    DateTime Date,
    string? Reference,
    decimal Amount,
    string Side,
    long? MatchedTransactionId,
    string? MatchedVoucherNo,
    DateTime? ReconciledOn,
    string? Remarks);
