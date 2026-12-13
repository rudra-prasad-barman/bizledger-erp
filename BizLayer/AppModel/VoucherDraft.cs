namespace BizLayer.AppModel;

public sealed record VoucherRow(
    long Id,
    string Number,
    DateTime Date,
    string PartyName,
    string Status,
    decimal Total);

public sealed record VoucherPartyOption(int Id, string Name);
public sealed record VoucherLedgerOption(int Id, string Name);
public sealed record VoucherModeOption(int Id, string Name);
public sealed record VoucherBankOption(int Id, string Name, bool IsDefault);
public sealed record VoucherOptions(
    IReadOnlyList<VoucherPartyOption> Parties,
    IReadOnlyList<VoucherLedgerOption> Ledgers,
    IReadOnlyList<VoucherLedgerOption> TransferLedgers,
    IReadOnlyList<VoucherModeOption> PaymentModes,
    IReadOnlyList<VoucherBankOption> Banks);

public sealed record QuickVoucherOptions(
    IReadOnlyList<VoucherLedgerOption> Ledgers,
    IReadOnlyList<VoucherModeOption> PaymentModes,
    IReadOnlyList<VoucherBankOption> Banks,
    string? BCode = null);

public sealed record SettlementDraft(
    string VoucherType,
    DateTime Date,
    int PartyId,
    decimal Amount,
    int? BankAccountId,
    int? PaymentModeId,
    string? Reference,
    string? Narration,
    IReadOnlyList<VoucherPaymentSplitDraft>? PaymentSplits = null,
    string? BCode = null);

public sealed record VoucherPaymentSplitDraft(
    int PaymentModeId,
    int? BankAccountId,
    decimal Amount,
    string? ReferenceNo);

public sealed record QuickVoucherDraft(
    string VoucherType,
    DateTime Date,
    int LedgerId,
    decimal Amount,
    int PaymentModeId,
    int? BankAccountId,
    string? Reference,
    string? Narration,
    string? BCode = null);

public sealed record JournalDraft(
    DateTime Date,
    string? Narration,
    IReadOnlyList<JournalDraftLine> Lines,
    string? BCode = null);

public sealed record JournalDraftLine(
    int LedgerId,
    string Side,
    decimal Amount,
    string? CategoryTag,
    int? CostCenterId,
    int? VehicleId,
    string? Narration);

public sealed record ContraDraft(
    DateTime Date,
    int FromLedgerId,
    int ToLedgerId,
    decimal Amount,
    string? Narration,
    string? BCode = null);
