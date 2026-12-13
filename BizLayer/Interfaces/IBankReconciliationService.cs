using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IBankReconciliationService
{
    Task<BankReconciliationPage> GetPageAsync(
        int companyId, int? bankAccountId, DateTime asOn, string? bcode);
    Task<long> AddStatementLineAsync(int companyId, int userId, BankStatementDraft draft);
    Task MatchAsync(
        int companyId, int userId, long reconciliationId, long transactionId, string? bcode);
    Task UnmatchAsync(int companyId, int userId, long reconciliationId, string? bcode);
}
