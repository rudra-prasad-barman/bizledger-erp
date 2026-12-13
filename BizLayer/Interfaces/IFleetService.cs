using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IFleetService
{
    Task<(IReadOnlyList<VehicleInfo> Rows, int Total, int Filtered)> SearchVehiclesAsync(
        int companyId, string? search, int start, int length, bool complianceOnly = false);
    Task<VehicleInfo?> GetVehicleAsync(int companyId, int vehicleId);
    Task<int> SaveVehicleAsync(int companyId, int userId, VehicleInfo vehicle);
    Task<FleetOptions> OptionsAsync(int companyId);
    Task<(IReadOnlyList<FleetTripRow> Rows, int Total, int Filtered)> SearchTripsAsync(
        int companyId, string? search, int start, int length);
    Task<long> PostTripAsync(int companyId, int userId, FleetTripDraft draft);
    Task<(IReadOnlyList<FleetExpenseRow> Rows, int Total, int Filtered)> SearchExpensesAsync(
        int companyId, string? search, int start, int length);
    Task<long> PostExpenseAsync(int companyId, int userId, FleetExpenseDraft draft);
    Task<VehicleProfitability?> ProfitabilityAsync(
        int companyId, int vehicleId, DateTime from, DateTime to, string? bcode);
}
