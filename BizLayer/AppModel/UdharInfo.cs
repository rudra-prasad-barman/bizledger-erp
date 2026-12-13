namespace BizLayer.AppModel;

public sealed record UdharPartyInfo(int PartyId, string PartyName, decimal BalanceDue);

public sealed record UdharBillInfo(
    long VoucherId,
    string VoucherNumber,
    DateTime VoucherDate,
    decimal TransactionAmount,
    decimal PaidAmount,
    decimal BalanceDue);

public sealed record UdharAllocationDraft(long BillVoucherId, decimal Amount);

public sealed record UdharPaymentSplitDraft(
    int PaymentModeId,
    int? BankAccountId,
    decimal Amount,
    string? ReferenceNo);

public sealed record UdharSettlementDraft(
    string SettlementType,
    DateTime Date,
    int PartyId,
    IReadOnlyList<UdharAllocationDraft> Allocations,
    IReadOnlyList<UdharPaymentSplitDraft> PaymentSplits,
    string? Narration);
