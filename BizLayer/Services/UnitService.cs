using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class UnitService : IUnitService
{
    private readonly UnitRepository _repository;

    public UnitService(UnitRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<UnitInfo>> GetAsync(int companyId) =>
        (await _repository.GetAsync(companyId))
            .Select(unit => new UnitInfo(
                unit.UnitId, unit.Name, unit.Symbol, unit.UqcCode, unit.DecimalPlaces, unit.IsActive))
            .ToArray();

    public Task SaveAsync(int companyId, UnitInfo unit)
    {
        if (unit.UnitId < 0 ||
            string.IsNullOrWhiteSpace(unit.Name) || unit.Name.Trim().Length > 50 ||
            string.IsNullOrWhiteSpace(unit.Symbol) || unit.Symbol.Trim().Length > 20 ||
            unit.UqcCode?.Length > 15 ||
            unit.DecimalPlaces is < 0 or > 3)
        {
            throw new ArgumentException("Check the unit name, symbol, UQC code and decimal places.");
        }

        return _repository.SaveAsync(companyId, new UnitRecord(
            unit.UnitId, unit.Name.Trim(), unit.Symbol.Trim(),
            string.IsNullOrWhiteSpace(unit.UqcCode) ? null : unit.UqcCode.Trim(),
            unit.DecimalPlaces, unit.IsActive));
    }
}
