namespace BizLayer.AppModel;

public sealed record VehicleInfo(
    int Id,
    string Number,
    string? Model,
    string? Owner,
    DateTime? InsuranceExpiry,
    DateTime? PermitExpiry,
    DateTime? FitnessExpiry,
    DateTime? PucExpiry,
    bool IsActive);

public sealed record FleetOption(int Id, string Name);
public sealed record FleetOptions(
    IReadOnlyList<FleetOption> Vehicles,
    IReadOnlyList<FleetOption> Customers,
    IReadOnlyList<FleetOption> SettlementLedgers,
    IReadOnlyList<FleetOption> PaymentModes,
    IReadOnlyList<FleetOption> Banks);

public sealed record FleetTripRow(
    long Id,
    DateTime Date,
    string VehicleNumber,
    string? From,
    string? To,
    string? Customer,
    string? VoucherNumber,
    decimal Amount,
    string? DriverName,
    decimal DriverPayAmount,
    string DriverPayStatus,
    decimal PaidAmount,
    decimal BalanceDue,
    string PaymentStatus);

public sealed record FleetExpenseRow(
    long Id,
    DateTime Date,
    string VehicleNumber,
    string ExpenseType,
    string? VoucherNumber,
    decimal Amount,
    string? Remarks,
    int? PaymentModeId,
    int? BankAccountId,
    string? DriverName,
    string? ReferenceNo);

public sealed record VehicleProfitability(
    string VehicleNumber,
    decimal TripIncome,
    decimal Fuel,
    decimal Maintenance,
    decimal LoanInterest,
    decimal OtherExpense,
    decimal TotalExpense,
    decimal NetProfit);

public sealed record FleetTripDraft(
    DateTime Date,
    int VehicleId,
    decimal Amount,
    int? CustomerId,
    int? SettlementLedgerId,
    string? From,
    string? To,
    string? Remarks,
    string? DriverName = null,
    string? DriverMobile = null,
    decimal DriverPayAmount = 0,
    string DriverPayStatus = "PAID",
    IReadOnlyList<FleetPaymentSplitDraft>? PaymentSplits = null);

public sealed record FleetPaymentSplitDraft(
    int PaymentModeId,
    int? BankAccountId,
    decimal Amount,
    string? ReferenceNo);

public sealed record FleetExpenseDraft(
    DateTime Date,
    int VehicleId,
    string ExpenseType,
    decimal Amount,
    int PaymentLedgerId,
    string? Remarks,
    int? PaymentModeId = null,
    int? BankAccountId = null,
    string? DriverName = null,
    string? ReferenceNo = null);
