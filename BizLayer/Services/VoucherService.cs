using System.Text.Json;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;
using AppVoucherOptions = BizLayer.AppModel.VoucherOptions;
using AppVoucherRow = BizLayer.AppModel.VoucherRow;

namespace BizLayer.Services;

public sealed class VoucherService : IVoucherService
{
    private static readonly HashSet<string> VoucherTypes = new(StringComparer.Ordinal)
    {
        "RECEIPT", "PAYMENT", "JOURNAL", "CONTRA"
    };

    private readonly VoucherRepository _repository;

    public VoucherService(VoucherRepository repository)
    {
        _repository = repository;
    }

    public async Task<(IReadOnlyList<AppVoucherRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string voucherType, string? search, int start, int length, string? bcode)
    {
        EnsureVoucherType(voucherType);
        var result = await _repository.SearchAsync(companyId, voucherType, search, start, length, bcode);
        return (result.Rows.Select(x => new AppVoucherRow(
            x.Id, x.Number, x.Date, x.PartyName, x.Status, x.Total)).ToArray(),
            result.Total, result.Filtered);
    }

    public async Task<AppVoucherOptions> OptionsAsync(
        int companyId, string voucherType, string? bcode)
    {
        EnsureVoucherType(voucherType);
        var options = await _repository.GetOptionsAsync(companyId, voucherType, bcode);
        return new AppVoucherOptions(
            options.Parties.Select(x => new VoucherPartyOption(x.Id, x.Name)).ToArray(),
            options.Ledgers.Select(x => new VoucherLedgerOption(x.Id, x.Name)).ToArray(),
            options.TransferLedgers.Select(x => new VoucherLedgerOption(x.Id, x.Name)).ToArray(),
            options.PaymentModes.Select(x => new VoucherModeOption(x.Id, x.Name)).ToArray(),
            options.Banks.Select(x => new VoucherBankOption(x.Id, x.Name, x.IsDefault)).ToArray());
    }

    public async Task<QuickVoucherOptions> QuickOptionsAsync(
        int companyId, string voucherType, string? bcode)
    {
        EnsureQuickVoucherType(voucherType);
        var options = await _repository.GetOptionsAsync(companyId, voucherType, bcode);
        var ledgers = await _repository.GetQuickLedgersAsync(companyId, voucherType);
        return new QuickVoucherOptions(
            ledgers.Select(x => new VoucherLedgerOption(x.Id, x.Name)).ToArray(),
            options.PaymentModes.Select(x => new VoucherModeOption(x.Id, x.Name)).ToArray(),
            options.Banks.Select(x => new VoucherBankOption(x.Id, x.Name, x.IsDefault)).ToArray(),
            bcode);
    }

    public async Task<long> PostQuickVoucherAsync(int companyId, int userId, QuickVoucherDraft draft)
    {
        EnsureQuickVoucherType(draft.VoucherType);
        if (draft.LedgerId <= 0 || draft.PaymentModeId <= 0 || draft.Amount <= 0 ||
            draft.Amount != decimal.Round(draft.Amount, 2))
        {
            throw new ArgumentException("Choose a ledger and payment mode, and enter a positive amount up to two decimal places.");
        }
        if ((draft.Reference?.Length ?? 0) > 100 || (draft.Narration?.Length ?? 0) > 1000)
        {
            throw new ArgumentException("Reference or narration is too long.");
        }
        if (!await _repository.IsActivePaymentModeAsync(companyId, draft.PaymentModeId))
        {
            throw new ArgumentException("Choose an active payment mode.");
        }
        if (draft.BankAccountId is int bankId && !await _repository.IsActiveBankAsync(companyId, bankId))
        {
            throw new ArgumentException("Choose an active bank account.");
        }

        var record = new QuickVoucherRecord(
            draft.VoucherType, draft.Date, draft.LedgerId, draft.Amount,
            draft.PaymentModeId, draft.BankAccountId, draft.Reference, draft.Narration);
        return await _repository.PostQuickVoucherAsync(companyId, userId, record, draft.BCode);
    }

    public async Task<long> PostSettlementAsync(int companyId, int userId, SettlementDraft draft)
    {
        if (draft.VoucherType is not ("RECEIPT" or "PAYMENT"))
        {
            throw new ArgumentException("Choose Receipt or Payment.");
        }

        if (draft.PartyId <= 0 || draft.Amount <= 0 ||
            draft.Amount != decimal.Round(draft.Amount, 2))
        {
            throw new ArgumentException("Select a party and enter an amount greater than zero.");
        }

        var splits = draft.PaymentSplits ?? Array.Empty<VoucherPaymentSplitDraft>();
        if (splits.Count == 0 &&
            (draft.BankAccountId.HasValue ? 1 : 0) + (draft.PaymentModeId.HasValue ? 1 : 0) != 1)
        {
            throw new ArgumentException("Choose exactly one bank account or payment mode.");
        }

        if (splits.Any(split => split.PaymentModeId <= 0 || split.Amount <= 0 ||
                split.Amount != decimal.Round(split.Amount, 2) ||
                (split.ReferenceNo?.Length ?? 0) > 80))
        {
            throw new ArgumentException("Each payment split needs a valid mode and a positive amount up to two decimal places.");
        }
        if (splits.Count > 0 && splits.Sum(split => split.Amount) != draft.Amount)
        {
            throw new ArgumentException("Payment splits must equal the voucher amount.");
        }
        foreach (var split in splits)
        {
            if (!await _repository.IsActivePaymentModeAsync(companyId, split.PaymentModeId))
            {
                throw new ArgumentException("Select an active payment mode for each payment split.");
            }
            if (split.BankAccountId is int bankId && !await _repository.IsActiveBankAsync(companyId, bankId))
            {
                throw new ArgumentException("Select an active bank account for each payment split.");
            }
        }

        var paymentSplitsJson = JsonSerializer.Serialize(splits.Select(split => new
        {
            payment_mode_id = split.PaymentModeId,
            bank_account_id = split.BankAccountId,
            amount = split.Amount,
            reference_no = string.IsNullOrWhiteSpace(split.ReferenceNo) ? null : split.ReferenceNo.Trim()
        }));
        return await _repository.PostSettlementAsync(
            companyId, userId, draft.VoucherType, draft.Date, draft.PartyId, draft.Amount,
            draft.BankAccountId, draft.PaymentModeId, draft.Reference, draft.Narration,
            paymentSplitsJson, draft.BCode);
    }

    public Task<long> PostJournalAsync(int companyId, int userId, JournalDraft draft)
    {
        if (draft.Lines.Count < 2)
        {
            throw new ArgumentException("A journal needs at least two lines.");
        }

        foreach (var line in draft.Lines)
        {
            if (line.LedgerId <= 0 || line.Side is not ("Dr" or "Cr") || line.Amount <= 0)
            {
                throw new ArgumentException("Each journal line needs a ledger, Dr/Cr side and positive amount.");
            }
        }

        var debit = draft.Lines.Where(x => x.Side == "Dr").Sum(x => x.Amount);
        var credit = draft.Lines.Where(x => x.Side == "Cr").Sum(x => x.Amount);
        if (debit == 0 || debit != credit)
        {
            throw new ArgumentException("Journal debits and credits must be equal and greater than zero.");
        }

        var linesJson = JsonSerializer.Serialize(draft.Lines.Select(x => new
        {
            ledger_id = x.LedgerId,
            dr_cr = x.Side,
            amount = x.Amount,
            category_tag = x.CategoryTag,
            cost_center_id = x.CostCenterId,
            vehicle_id = x.VehicleId,
            narration = x.Narration
        }));
        return _repository.PostJournalAsync(
            companyId, userId, draft.Date, linesJson, draft.Narration, draft.BCode);
    }

    public Task<long> PostContraAsync(int companyId, int userId, ContraDraft draft)
    {
        if (draft.FromLedgerId <= 0 || draft.ToLedgerId <= 0 ||
            draft.FromLedgerId == draft.ToLedgerId || draft.Amount <= 0)
        {
            throw new ArgumentException("Choose different cash/bank ledgers and enter an amount greater than zero.");
        }

        return _repository.PostContraAsync(
            companyId, userId, draft.Date, draft.FromLedgerId, draft.ToLedgerId,
            draft.Amount, draft.Narration, draft.BCode);
    }

    public Task CancelAsync(
        int companyId, int userId, long voucherId, string expectedVoucherType, string? reason,
        string? bcode)
    {
        if (voucherId <= 0)
        {
            throw new ArgumentException("Select a valid voucher.");
        }

        if (expectedVoucherType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN" or
                "RECEIPT" or "PAYMENT" or "JOURNAL" or "CONTRA"))
        {
            throw new ArgumentException("Choose a valid voucher type.");
        }

        if (reason?.Length > 500)
        {
            throw new ArgumentException("Cancellation reason cannot exceed 500 characters.");
        }

        return _repository.CancelAsync(
            companyId, userId, voucherId, expectedVoucherType, reason, bcode);
    }

    private static void EnsureVoucherType(string voucherType)
    {
        if (!VoucherTypes.Contains(voucherType))
        {
            throw new ArgumentException("Choose Receipt, Payment, Journal or Contra.");
        }
    }

    private static void EnsureQuickVoucherType(string voucherType)
    {
        if (voucherType is not ("RECEIPT" or "PAYMENT"))
        {
            throw new ArgumentException("Choose Quick Expense or Quick Income.");
        }
    }
}
