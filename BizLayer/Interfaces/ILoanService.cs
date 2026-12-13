using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface ILoanService
{
    Task<(IReadOnlyList<LoanInfo> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length);
    Task<LoanInfo?> GetAsync(int companyId, int loanId);
    Task<LoanOptions> OptionsAsync(int companyId);
    Task<int> SaveAsync(int companyId, int userId, LoanDraft draft);
    Task<bool> DeleteAsync(int companyId, int userId, int loanId);
    Task<long> PostDisbursementAsync(int companyId, int userId, LoanDisbursementDraft draft);
    Task<long> PostEmiAsync(int companyId, int userId, LoanEmiDraft draft);
    Task<IReadOnlyList<LoanOutstandingRow>> OutstandingAsync(int companyId, DateTime asOn, string? bcode);
    Task<IReadOnlyList<LoanEmiPaymentInfo>> EmiListAsync(int companyId);
}
