namespace BizLayer.AppModel;

public sealed record LoanInfo(
    int Id,
    int? VehicleId,
    string Name,
    string? Lender,
    string? AccountNo,
    string Type,
    decimal Principal,
    decimal InterestRate,
    decimal Emi,
    int TotalInstallments,
    int PaidInstallments,
    decimal Outstanding,
    DateTime StartDate,
    DateTime? NextEmiDate,
    int PrincipalLedgerId,
    string PrincipalLedger,
    int InterestLedgerId,
    string InterestLedger,
    string? Vehicle,
    string Status,
    bool IsDisbursed);

public sealed record LoanOption(int Id, string Name);
public sealed record LoanOptions(
    IReadOnlyList<LoanOption> Vehicles,
    IReadOnlyList<LoanOption> PrincipalLedgers,
    IReadOnlyList<LoanOption> InterestLedgers,
    IReadOnlyList<LoanOption> CashBankLedgers,
    IReadOnlyList<LoanOption> PaymentModes);

public sealed record LoanOutstandingRow(
    int LoanId,
    string Name,
    string Type,
    decimal Principal,
    decimal Emi,
    int PaidInstallments,
    int TotalInstallments,
    decimal ScheduleOutstanding,
    decimal LedgerBalance,
    DateTime? NextEmiDate,
    string Status);

public sealed record LoanEmiPaymentInfo(
    long PaymentId,
    int LoanId,
    string LoanName,
    string? VehicleNumber,
    DateTime PaymentDate,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal PenaltyAmount,
    decimal PaidAmount,
    string? PaymentMode,
    string? ReferenceNo,
    string VoucherNumber);

public sealed record LoanDraft(
    int Id,
    int? VehicleId,
    string Name,
    string? Lender,
    string? AccountNo,
    string Type,
    decimal Principal,
    decimal InterestRate,
    decimal Emi,
    int TotalInstallments,
    DateTime StartDate,
    DateTime? NextEmiDate,
    int PrincipalLedgerId,
    int InterestLedgerId);

public sealed record LoanDisbursementDraft(
    int LoanId,
    DateTime Date,
    int BankLedgerId,
    string? Narration);

public sealed record LoanEmiDraft(
    int LoanId,
    DateTime Date,
    int PaymentLedgerId,
    decimal Penalty,
    int? PaymentModeId,
    string? Reference,
    string? Remarks);
