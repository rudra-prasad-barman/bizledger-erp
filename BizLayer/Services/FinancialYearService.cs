using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class FinancialYearService : IFinancialYearService
{
    private readonly FinancialYearRepository _repository;

    public FinancialYearService(FinancialYearRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<FinancialYearInfo>> GetAsync(int companyId) =>
        (await _repository.GetAsync(companyId))
            .Select(year => new FinancialYearInfo(
                year.FinancialYearId, year.Label, year.StartDate, year.EndDate,
                year.IsClosed, year.IsCurrent))
            .ToArray();

    public Task<int> CreateAsync(
        int companyId, int userId, string label, DateTime startDate, DateTime endDate, bool isCurrent)
    {
        if (string.IsNullOrWhiteSpace(label) || label.Trim().Length > 10)
        {
            throw new ArgumentException("Enter a financial year label of at most 10 characters.");
        }
        if (startDate == default || endDate.Date <= startDate.Date)
        {
            throw new ArgumentException("Financial year end date must be after its start date.");
        }

        return _repository.CreateAsync(
            companyId, userId, label.Trim(), startDate.Date, endDate.Date, isCurrent);
    }

    public Task SetStateAsync(
        int companyId, int userId, int financialYearId, bool isCurrent, bool isClosed)
    {
        if (financialYearId <= 0)
        {
            throw new ArgumentException("Select a financial year.");
        }

        return _repository.SetStateAsync(companyId, userId, financialYearId, isCurrent, isClosed);
    }
}
