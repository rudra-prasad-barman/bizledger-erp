using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;
using LoanEntity = DBLayer.Entities.Loan;
using LoanDraftEntity = DBLayer.Entities.LoanDraft;
using LoanOptionEntity = DBLayer.Entities.LoanOption;

namespace BizLayer.Services;

public sealed class LoanService : ILoanService
{
    private readonly LoanRepository _repository;

    public LoanService(LoanRepository repository)
    {
        _repository = repository;
    }

    public async Task<(IReadOnlyList<LoanInfo> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length)
    {
        var result = await _repository.SearchAsync(companyId, search, start, length);
        return (result.Rows.Select(Map).ToArray(), result.Total, result.Filtered);
    }

    public async Task<LoanInfo?> GetAsync(int companyId, int loanId)
    {
        var loan = await _repository.GetAsync(companyId, loanId);
        return loan is null ? null : Map(loan);
    }

    public async Task<BizLayer.AppModel.LoanOptions> OptionsAsync(int companyId)
    {
        var options = await _repository.GetOptionsAsync(companyId);
        return new BizLayer.AppModel.LoanOptions(
            options.Vehicles.Select(Map).ToArray(),
            options.PrincipalLedgers.Select(Map).ToArray(),
            options.InterestLedgers.Select(Map).ToArray(),
            options.CashBankLedgers.Select(Map).ToArray(),
            options.PaymentModes.Select(Map).ToArray());
    }

    public async Task<int> SaveAsync(int companyId, int userId, BizLayer.AppModel.LoanDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            throw new ArgumentException("Loan name is required.");
        }

        if (draft.Type is not ("CAR_LOAN" or "BUSINESS_LOAN"))
        {
            throw new ArgumentException("Choose a valid loan type.");
        }

        if (draft.Principal <= 0 || draft.InterestRate < 0 || draft.Emi <= 0 ||
            draft.TotalInstallments <= 0 || draft.PrincipalLedgerId <= 0 || draft.InterestLedgerId <= 0)
        {
            throw new ArgumentException("Enter valid loan terms and select both ledger accounts.");
        }

        if (draft.NextEmiDate.HasValue && draft.NextEmiDate.Value.Date < draft.StartDate.Date)
        {
            throw new ArgumentException("The next EMI date cannot be before the loan start date.");
        }

        return await _repository.UpsertAsync(companyId, userId, new LoanDraftEntity(
            draft.Id, draft.VehicleId is > 0 ? draft.VehicleId : null,
            draft.Name.Trim(), draft.Lender?.Trim(), draft.AccountNo?.Trim(),
            draft.Type, draft.Principal, draft.InterestRate, draft.Emi,
            draft.TotalInstallments, draft.StartDate, draft.NextEmiDate,
            draft.PrincipalLedgerId, draft.InterestLedgerId));
    }

    public Task<bool> DeleteAsync(int companyId, int userId, int loanId) =>
        _repository.DeleteAsync(companyId, userId, loanId);

    public async Task<long> PostDisbursementAsync(
        int companyId, int userId, LoanDisbursementDraft draft)
    {
        var loan = await _repository.GetAsync(companyId, draft.LoanId)
            ?? throw new ArgumentException("Loan not found.");
        if (loan.Status != "ACTIVE" || loan.IsDisbursed)
        {
            throw new ArgumentException("Only an active, not-yet-disbursed loan can be disbursed.");
        }

        if (draft.BankLedgerId <= 0 || draft.Date.Date < loan.StartDate.Date)
        {
            throw new ArgumentException("Select a cash/bank ledger and a valid disbursement date.");
        }

        return await _repository.PostDisbursementAsync(
            companyId, userId, draft.LoanId, draft.Date, draft.BankLedgerId, draft.Narration);
    }

    public async Task<long> PostEmiAsync(int companyId, int userId, LoanEmiDraft draft)
    {
        var loan = await _repository.GetAsync(companyId, draft.LoanId)
            ?? throw new ArgumentException("Loan not found.");
        if (loan.Status != "ACTIVE" || !loan.IsDisbursed ||
            loan.PaidInstallments >= loan.TotalInstallments)
        {
            throw new ArgumentException("Only an active, disbursed loan with unpaid installments can receive an EMI.");
        }

        if (draft.PaymentLedgerId <= 0 || draft.Penalty < 0 ||
            draft.Date.Date < loan.StartDate.Date)
        {
            throw new ArgumentException("Select a cash/bank payment ledger and enter valid payment details.");
        }

        return await _repository.PostEmiAsync(
            companyId, userId, draft.LoanId, draft.Date, draft.PaymentLedgerId,
            draft.Penalty, draft.PaymentModeId, draft.Reference, draft.Remarks);
    }

    public async Task<IReadOnlyList<LoanOutstandingRow>> OutstandingAsync(
        int companyId, DateTime asOn, string? bcode)
    {
        var rows = await _repository.OutstandingAsync(companyId, asOn, bcode);
        return rows.Select(x => new LoanOutstandingRow(
            x.LoanId, x.Name, x.Type, x.Principal, x.Emi, x.PaidInstallments,
            x.TotalInstallments, x.ScheduleOutstanding, x.LedgerBalance,
            x.NextEmiDate, x.Status)).ToArray();
    }

    public async Task<IReadOnlyList<LoanEmiPaymentInfo>> EmiListAsync(int companyId)
    {
        var rows = await _repository.EmiListAsync(companyId);
        return rows.Select(row => new LoanEmiPaymentInfo(
            row.PaymentId, row.LoanId, row.LoanName, row.VehicleNumber,
            row.PaymentDate, row.PrincipalPaid, row.InterestPaid, row.PenaltyAmount,
            row.PaidAmount, row.PaymentMode, row.ReferenceNo, row.VoucherNumber)).ToArray();
    }

    private static LoanInfo Map(LoanEntity x) => new(
        x.Id, x.VehicleId, x.Name, x.Lender, x.AccountNo, x.Type, x.Principal,
        x.InterestRate, x.Emi, x.TotalInstallments, x.PaidInstallments,
        x.Outstanding, x.StartDate, x.NextEmiDate, x.PrincipalLedgerId,
        x.PrincipalLedger, x.InterestLedgerId, x.InterestLedger, x.Vehicle,
        x.Status, x.IsDisbursed);

    private static BizLayer.AppModel.LoanOption Map(LoanOptionEntity x) => new(x.Id, x.Name);
}
