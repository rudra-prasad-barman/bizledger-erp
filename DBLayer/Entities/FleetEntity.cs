namespace DBLayer.Entities;

public sealed record Vehicle(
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

public sealed record TripRow(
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

public sealed record ExpenseRow(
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
