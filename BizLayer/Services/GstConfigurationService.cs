using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class GstConfigurationService : IGstConfigurationService
{
    private readonly GstConfigurationRepository _repository;

    public GstConfigurationService(GstConfigurationRepository repository)
    {
        _repository = repository;
    }

    public async Task<GstConfigurationInfo> GetAsync(int companyId)
    {
        var configuration = await _repository.GetAsync(companyId);
        return new GstConfigurationInfo(
            configuration.RegistrationType, configuration.Gstin, configuration.EnableGst,
            configuration.EwayBillThreshold, configuration.EnableReverseCharge,
            configuration.CompositionTaxRate);
    }

    public Task SaveAsync(int companyId, int userId, GstConfigurationInfo configuration)
    {
        if (companyId <= 0 || userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(companyId));
        }

        if (configuration.RegistrationType is not ("REGULAR" or "COMPOSITION" or "UNREGISTERED"))
        {
            throw new ArgumentException("Choose a valid GST registration type.");
        }

        if (configuration.RegistrationType != "UNREGISTERED" &&
            string.IsNullOrWhiteSpace(configuration.Gstin))
        {
            throw new ArgumentException("GSTIN is required for registered businesses.");
        }

        if (!string.IsNullOrWhiteSpace(configuration.Gstin) && configuration.Gstin.Trim().Length != 15)
        {
            throw new ArgumentException("GSTIN must contain exactly 15 characters.");
        }

        if (configuration.EwayBillThreshold < 0 ||
            configuration.EwayBillThreshold > 999999999999.99m ||
            configuration.EwayBillThreshold != decimal.Round(configuration.EwayBillThreshold, 2) ||
            configuration.CompositionTaxRate < 0 || configuration.CompositionTaxRate > 999.99m ||
            configuration.CompositionTaxRate != decimal.Round(configuration.CompositionTaxRate, 2))
        {
            throw new ArgumentException("GST threshold and composition rate must fit their database precision.");
        }

        return _repository.SaveAsync(companyId, userId, new DBLayer.Entities.GstConfigurationRecord(
            configuration.RegistrationType,
            string.IsNullOrWhiteSpace(configuration.Gstin) ? null : configuration.Gstin.Trim().ToUpperInvariant(),
            configuration.EnableGst,
            configuration.EwayBillThreshold,
            configuration.EnableReverseCharge,
            configuration.CompositionTaxRate));
    }
}
