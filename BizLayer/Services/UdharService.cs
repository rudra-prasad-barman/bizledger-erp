using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class UdharService : IUdharService
{
    private readonly UdharRepository _repository;

    public UdharService(UdharRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<UdharPartyInfo>> PendingPartiesAsync(
        int companyId, string settlementType)
    {
        EnsureSettlementType(settlementType);
        var parties = await _repository.GetPendingPartiesAsync(companyId, settlementType);
        return parties.Select(party => new UdharPartyInfo(
            party.PartyId, party.PartyName, party.BalanceDue)).ToArray();
    }

    public async Task<IReadOnlyList<UdharBillInfo>> PendingBillsAsync(
        int companyId, string settlementType, int partyId)
    {
        EnsureSettlementType(settlementType);
        if (partyId <= 0)
        {
            throw new ArgumentException("Select a party.");
        }

        var bills = await _repository.GetPendingBillsAsync(companyId, settlementType, partyId);
        return bills.Select(bill => new UdharBillInfo(
            bill.VoucherId, bill.VoucherNumber, bill.VoucherDate,
            bill.TransactionAmount, bill.PaidAmount, bill.BalanceDue)).ToArray();
    }

    public async Task<long> SettleAsync(int companyId, int userId, UdharSettlementDraft draft)
    {
        EnsureSettlementType(draft.SettlementType);
        if (draft.PartyId <= 0)
        {
            throw new ArgumentException("Select a party.");
        }
        if (draft.Date == default)
        {
            throw new ArgumentException("Select a payment date.");
        }
        if (draft.Allocations.Count == 0 || draft.Allocations.Any(allocation =>
                allocation.BillVoucherId <= 0 || allocation.Amount <= 0 ||
                allocation.Amount != decimal.Round(allocation.Amount, 2)) ||
            draft.Allocations.Select(allocation => allocation.BillVoucherId).Distinct().Count() != draft.Allocations.Count)
        {
            throw new ArgumentException("Allocate a positive amount to each pending bill only once.");
        }
        if (draft.PaymentSplits.Count == 0 || draft.PaymentSplits.Any(split =>
                split.PaymentModeId <= 0 || split.Amount <= 0 ||
                split.Amount != decimal.Round(split.Amount, 2) ||
                (split.ReferenceNo?.Length ?? 0) > 80))
        {
            throw new ArgumentException("Add valid payment modes and positive amounts up to two decimal places.");
        }

        var allocatedTotal = draft.Allocations.Sum(allocation => allocation.Amount);
        var splitTotal = draft.PaymentSplits.Sum(split => split.Amount);
        if (allocatedTotal != splitTotal)
        {
            throw new ArgumentException("Payment splits must equal the total allocated to bills.");
        }

        foreach (var split in draft.PaymentSplits)
        {
            if (!await _repository.IsActivePaymentModeAsync(companyId, split.PaymentModeId))
            {
                throw new ArgumentException("Choose an active payment mode for each payment split.");
            }
            if (split.BankAccountId is int bankId && !await _repository.IsActiveBankAsync(companyId, bankId))
            {
                throw new ArgumentException("Choose an active bank account for each payment split.");
            }
        }

        var record = new UdharSettlementRecord(
            draft.SettlementType,
            draft.Date,
            draft.PartyId,
            draft.Allocations.Select(allocation =>
                new UdharAllocationRecord(allocation.BillVoucherId, allocation.Amount)).ToArray(),
            draft.PaymentSplits.Select(split => new UdharPaymentSplitRecord(
                split.PaymentModeId, split.BankAccountId, split.Amount, split.ReferenceNo)).ToArray(),
            draft.Narration);
        return await _repository.PostSettlementAsync(companyId, userId, record);
    }

    private static void EnsureSettlementType(string settlementType)
    {
        if (settlementType is not ("RECEIPT" or "PAYMENT"))
        {
            throw new ArgumentException("Choose Customer Udhar or Vendor Udhar.");
        }
    }
}
