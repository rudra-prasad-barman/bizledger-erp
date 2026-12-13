using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;
using System.Text.Json;
using FleetOptionEntity = DBLayer.Entities.FleetOption;
using FleetVehicleEntity = DBLayer.Entities.Vehicle;

namespace BizLayer.Services;

public sealed class FleetService : IFleetService
{
    private static readonly HashSet<string> ExpenseTypes = new(StringComparer.Ordinal)
    {
        "FUEL", "MAINTENANCE", "INSURANCE", "PERMIT", "DRIVER", "PUC", "FITNESS", "OTHER"
    };

    private readonly FleetRepository _repository;

    public FleetService(FleetRepository repository)
    {
        _repository = repository;
    }

    public async Task<(IReadOnlyList<VehicleInfo> Rows, int Total, int Filtered)> SearchVehiclesAsync(
        int companyId, string? search, int start, int length, bool complianceOnly = false)
    {
        var result = await _repository.SearchVehiclesAsync(companyId, search, start, length, complianceOnly);
        return (result.Rows.Select(Map).ToArray(), result.Total, result.Filtered);
    }

    public async Task<VehicleInfo?> GetVehicleAsync(int companyId, int vehicleId)
    {
        var vehicle = await _repository.GetVehicleAsync(companyId, vehicleId);
        return vehicle is null ? null : Map(vehicle);
    }

    public async Task<int> SaveVehicleAsync(int companyId, int userId, VehicleInfo vehicle)
    {
        if (string.IsNullOrWhiteSpace(vehicle.Number))
        {
            throw new ArgumentException("Vehicle number is required.");
        }

        return await _repository.UpsertVehicleAsync(companyId, userId, new FleetVehicleEntity(
            vehicle.Id, vehicle.Number.Trim(), vehicle.Model?.Trim(), vehicle.Owner?.Trim(),
            vehicle.InsuranceExpiry, vehicle.PermitExpiry, vehicle.FitnessExpiry,
            vehicle.PucExpiry, vehicle.IsActive));
    }

    public async Task<BizLayer.AppModel.FleetOptions> OptionsAsync(int companyId)
    {
        var options = await _repository.GetOptionsAsync(companyId);
        return new BizLayer.AppModel.FleetOptions(
            options.Vehicles.Select(Map).ToArray(),
            options.Customers.Select(Map).ToArray(),
            options.SettlementLedgers.Select(Map).ToArray(),
            options.PaymentModes.Select(Map).ToArray(),
            options.Banks.Select(Map).ToArray());
    }

    public async Task<(IReadOnlyList<FleetTripRow> Rows, int Total, int Filtered)> SearchTripsAsync(
        int companyId, string? search, int start, int length)
    {
        var result = await _repository.SearchTripsAsync(companyId, search, start, length);
        return (result.Rows.Select(x => new FleetTripRow(
            x.Id, x.Date, x.VehicleNumber, x.From, x.To, x.Customer, x.VoucherNumber, x.Amount,
            x.DriverName, x.DriverPayAmount, x.DriverPayStatus,
            x.PaidAmount, x.BalanceDue, x.PaymentStatus)).ToArray(),
            result.Total, result.Filtered);
    }

    public Task<long> PostTripAsync(int companyId, int userId, FleetTripDraft draft)
    {
        if (draft.VehicleId <= 0 || draft.Amount <= 0 ||
            draft.Amount != decimal.Round(draft.Amount, 2))
        {
            throw new ArgumentException("Select a vehicle and enter a positive trip amount up to two decimal places.");
        }

        var splits = draft.PaymentSplits ?? Array.Empty<FleetPaymentSplitDraft>();
        if (splits.Count == 0 &&
            (draft.CustomerId.HasValue ? 1 : 0) + (draft.SettlementLedgerId.HasValue ? 1 : 0) != 1)
        {
            throw new ArgumentException("Choose either a customer or a direct cash/bank settlement.");
        }
        if (splits.Count > 0 && draft.SettlementLedgerId.HasValue)
        {
            throw new ArgumentException("Use payment splits or a direct settlement ledger, not both.");
        }
        if (splits.Any(split => split.PaymentModeId <= 0 || split.Amount <= 0 ||
                                split.Amount != decimal.Round(split.Amount, 2) ||
                                split.ReferenceNo?.Length > 60))
        {
            throw new ArgumentException("Each trip payment split needs an active mode and a positive amount up to two decimal places.");
        }
        if (splits.Any(split => split.PaymentModeId <= 0) ||
            splits.Any(split => split.BankAccountId is <= 0))
        {
            throw new ArgumentException("Choose valid payment mode and bank account values.");
        }
        if (draft.DriverPayAmount < 0 ||
            draft.DriverPayAmount != decimal.Round(draft.DriverPayAmount, 2) ||
            draft.DriverPayStatus is not ("PAID" or "UNPAID"))
        {
            throw new ArgumentException("Enter a valid driver payment amount and status.");
        }
        if (draft.DriverPayAmount > 0 && string.IsNullOrWhiteSpace(draft.DriverName))
        {
            throw new ArgumentException("Driver name is required when driver pay is entered.");
        }

        return _repository.PostTripAsync(
            companyId, userId, draft.Date, draft.VehicleId, draft.Amount,
            draft.CustomerId, draft.SettlementLedgerId, draft.From, draft.To, draft.Remarks,
            draft.DriverName?.Trim(), draft.DriverMobile?.Trim(), draft.DriverPayAmount,
            draft.DriverPayStatus, SerializePaymentSplits(splits));
    }

    public async Task<(IReadOnlyList<FleetExpenseRow> Rows, int Total, int Filtered)> SearchExpensesAsync(
        int companyId, string? search, int start, int length)
    {
        var result = await _repository.SearchExpensesAsync(companyId, search, start, length);
        return (result.Rows.Select(x => new FleetExpenseRow(
            x.Id, x.Date, x.VehicleNumber, x.ExpenseType, x.VoucherNumber, x.Amount, x.Remarks,
            x.PaymentModeId, x.BankAccountId, x.DriverName, x.ReferenceNo)).ToArray(),
            result.Total, result.Filtered);
    }

    public Task<long> PostExpenseAsync(int companyId, int userId, FleetExpenseDraft draft)
    {
        if (draft.VehicleId <= 0 ||
            (draft.PaymentLedgerId <= 0 && draft.PaymentModeId is not > 0) ||
            draft.Amount <= 0 || draft.Amount != decimal.Round(draft.Amount, 2))
        {
            throw new ArgumentException("Select a vehicle and payment account, and enter a positive amount up to two decimal places.");
        }

        if (!ExpenseTypes.Contains(draft.ExpenseType))
        {
            throw new ArgumentException("Choose a valid vehicle expense type.");
        }
        if (draft.ExpenseType == "DRIVER" && string.IsNullOrWhiteSpace(draft.DriverName))
        {
            throw new ArgumentException("Driver name is required for a driver expense.");
        }
        if (draft.ReferenceNo?.Length > 60)
        {
            throw new ArgumentException("Reference number cannot exceed 60 characters.");
        }

        return _repository.PostExpenseAsync(
            companyId, userId, draft.Date, draft.VehicleId, draft.ExpenseType,
            draft.Amount, draft.PaymentLedgerId, draft.Remarks, draft.PaymentModeId,
            draft.BankAccountId, draft.DriverName?.Trim(), draft.ReferenceNo?.Trim());
    }

    public async Task<BizLayer.AppModel.VehicleProfitability?> ProfitabilityAsync(
        int companyId, int vehicleId, DateTime from, DateTime to, string? bcode)
    {
        if (vehicleId <= 0 || from.Date > to.Date)
        {
            throw new ArgumentException("Choose a vehicle and a valid date range.");
        }

        var result = await _repository.ProfitabilityAsync(companyId, vehicleId, from, to, bcode);
        return result is null ? null : new BizLayer.AppModel.VehicleProfitability(
            result.VehicleNumber, result.TripIncome, result.Fuel, result.Maintenance,
            result.LoanInterest, result.OtherExpense, result.TotalExpense, result.NetProfit);
    }

    private static VehicleInfo Map(FleetVehicleEntity x) => new(
        x.Id, x.Number, x.Model, x.Owner, x.InsuranceExpiry, x.PermitExpiry,
        x.FitnessExpiry, x.PucExpiry, x.IsActive);

    private static BizLayer.AppModel.FleetOption Map(FleetOptionEntity x) => new(x.Id, x.Name);

    private static string? SerializePaymentSplits(IReadOnlyList<FleetPaymentSplitDraft> splits) =>
        splits.Count == 0
            ? null
            : JsonSerializer.Serialize(splits.Select(split => new
            {
                payment_mode_id = split.PaymentModeId,
                bank_account_id = split.BankAccountId,
                amount = split.Amount,
                reference_no = split.ReferenceNo
            }));
}
