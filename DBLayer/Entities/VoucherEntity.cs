namespace DBLayer.Entities;

public sealed record VoucherRow(
    long Id,
    string Number,
    DateTime Date,
    string PartyName,
    string Status,
    decimal Total);

public sealed record VoucherParty(int Id, string Name);
public sealed record VoucherLedger(int Id, string Name);
public sealed record VoucherPaymentMode(int Id, string Name);
public sealed record VoucherBank(int Id, string Name, bool IsDefault);
public sealed record QuickVoucherRecord(
    string VoucherType,
    DateTime Date,
    int LedgerId,
    decimal Amount,
    int PaymentModeId,
    int? BankAccountId,
    string? Reference,
    string? Narration);
public sealed record VoucherOptions(
    IReadOnlyList<VoucherParty> Parties,
    IReadOnlyList<VoucherLedger> Ledgers,
    IReadOnlyList<VoucherLedger> TransferLedgers,
    IReadOnlyList<VoucherPaymentMode> PaymentModes,
    IReadOnlyList<VoucherBank> Banks);
