namespace BizLayer.AppModel;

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

public sealed record BankReconciliationPage(
    IReadOnlyList<BankOption> Banks,
    BankOption? SelectedBank,
    DateTime AsOn,
    IReadOnlyList<BankBookEntry> UnreconciledBookEntries,
    IReadOnlyList<BankStatementLine> StatementLines);

public sealed record BankStatementDraft(
    int BankAccountId,
    DateTime Date,
    string? Reference,
    decimal Amount,
    string Side,
    long? MatchedTransactionId,
    string? Remarks,
    string? BCode);
