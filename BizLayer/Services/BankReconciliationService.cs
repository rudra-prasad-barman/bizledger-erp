using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;
using BankOptionEntity = DBLayer.Entities.BankOption;
using BankBookEntryEntity = DBLayer.Entities.BankBookEntry;
using BankStatementLineEntity = DBLayer.Entities.BankStatementLine;

namespace BizLayer.Services;

public sealed class BankReconciliationService : IBankReconciliationService
{
    private readonly BankReconciliationRepository _repository;

    public BankReconciliationService(BankReconciliationRepository repository)
    {
        _repository = repository;
    }

    public async Task<BankReconciliationPage> GetPageAsync(
        int companyId, int? bankAccountId, DateTime asOn, string? bcode)
    {
        var banks = (await _repository.GetBanksAsync(companyId, bcode)).Select(Map).ToArray();
        if (banks.Length == 0)
        {
            return new BankReconciliationPage(
                banks, null, asOn.Date, Array.Empty<BankBookEntry>(), Array.Empty<BankStatementLine>());
        }

        var selectedBank = bankAccountId.HasValue
            ? banks.SingleOrDefault(x => x.Id == bankAccountId.Value)
                ?? throw new ArgumentException("The selected bank account is not available.")
            : banks[0];
        var bookEntries = await _repository.GetUnreconciledBookEntriesAsync(
            companyId, selectedBank.Id, asOn, bcode);
        var statementLines = await _repository.GetStatementLinesAsync(
            companyId, selectedBank.Id, asOn, bcode);
        return new BankReconciliationPage(
            banks, selectedBank, asOn.Date, bookEntries.Select(Map).ToArray(),
            statementLines.Select(Map).ToArray());
    }

    public Task<long> AddStatementLineAsync(
        int companyId, int userId, BankStatementDraft draft)
    {
        if (draft.BankAccountId <= 0 || draft.Date == default || draft.Amount <= 0 ||
            draft.Side is not ("Dr" or "Cr"))
        {
            throw new ArgumentException("Enter a valid bank statement date, positive amount, and Dr/Cr side.");
        }

        if (draft.Reference?.Length > 80)
        {
            throw new ArgumentException("Statement reference must be 80 characters or fewer.");
        }

        if (draft.MatchedTransactionId is <= 0)
        {
            throw new ArgumentException("Choose a valid book entry to match, or leave it unmatched.");
        }

        return _repository.CreateStatementLineAsync(
            companyId, userId, draft.BankAccountId, draft.Date, draft.Reference?.Trim(),
            draft.Amount, draft.Side, draft.MatchedTransactionId, draft.Remarks?.Trim(),
            draft.BCode);
    }

    public Task MatchAsync(
        int companyId, int userId, long reconciliationId, long transactionId, string? bcode)
    {
        if (reconciliationId <= 0 || transactionId <= 0)
        {
            throw new ArgumentException("Select a valid statement line and book entry.");
        }

        return _repository.MatchAsync(companyId, userId, reconciliationId, transactionId, bcode);
    }

    public Task UnmatchAsync(int companyId, int userId, long reconciliationId, string? bcode)
    {
        if (reconciliationId <= 0)
        {
            throw new ArgumentException("Select a valid statement line.");
        }

        return _repository.UnmatchAsync(companyId, userId, reconciliationId, bcode);
    }

    private static BankOption Map(BankOptionEntity x) => new(x.Id, x.Name, x.LedgerId);

    private static BankBookEntry Map(BankBookEntryEntity x) => new(
        x.TransactionId, x.Date, x.VoucherNo, x.Side, x.Amount, x.Narration);

    private static BankStatementLine Map(BankStatementLineEntity x) => new(
        x.Id, x.Date, x.Reference, x.Amount, x.Side, x.MatchedTransactionId,
        x.MatchedVoucherNo, x.ReconciledOn, x.Remarks);
}
