namespace DBLayer.Entities;

public sealed record UdharPartyRecord(int PartyId, string PartyName, decimal BalanceDue);

public sealed record UdharBillRecord(
    long VoucherId,
    string VoucherNumber,
    DateTime VoucherDate,
    decimal TransactionAmount,
    decimal PaidAmount,
    decimal BalanceDue);

public sealed record UdharAllocationRecord(long BillVoucherId, decimal Amount);

public sealed record UdharPaymentSplitRecord(
    int PaymentModeId,
    int? BankAccountId,
    decimal Amount,
    string? ReferenceNo);

public sealed record UdharSettlementRecord(
    string SettlementType,
    DateTime Date,
    int PartyId,
    IReadOnlyList<UdharAllocationRecord> Allocations,
    IReadOnlyList<UdharPaymentSplitRecord> PaymentSplits,
    string? Narration);
