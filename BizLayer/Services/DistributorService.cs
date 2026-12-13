using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Data.Distributor;
using DBLayer.Entities;

namespace BizLayer.Services;

public sealed class DistributorService : IDistributorService
{
    private readonly IAdoDistributor _ado;

    public DistributorService(IAdoDistributor ado)
    {
        _ado = ado;
    }

    public async Task<IReadOnlyList<DistributorInfo>> SearchAsync(int companyId, string? search) =>
        (await _ado.SearchAsync(companyId, search)).Select(Map).ToArray();

    public async Task<DistributorInfo?> GetAsync(int companyId, int customerId) =>
        (await _ado.GetAsync(companyId, customerId)) is { } record ? Map(record) : null;

    public Task<int> UpsertAsync(int companyId, int userId, DistributorInfo distributor)
    {
        if (string.IsNullOrWhiteSpace(distributor.Name))
            throw new ArgumentException("Distributor name is required.", nameof(distributor.Name));
        if (distributor.Name.Trim().Length > 200)
            throw new ArgumentException("Distributor name cannot exceed 200 characters.", nameof(distributor.Name));
        ValidateLength(distributor.Code, 30, "Distributor code");
        ValidateLength(distributor.ProprietorName, 150, "Proprietor name");
        ValidateLength(distributor.City, 80, "City");
        ValidateLength(distributor.PinCode, 10, "PIN code");
        ValidateLength(distributor.StateName, 60, "State");
        ValidateLength(distributor.StateCode, 2, "State code");
        ValidateLength(distributor.Gstin, 15, "GSTIN");
        ValidateLength(distributor.Pan, 10, "PAN");
        BizLayer.Validation.TaxIdValidator.EnsureValid(distributor.Gstin, distributor.Pan);
        ValidateLength(distributor.Mobile, 30, "Mobile");
        ValidateLength(distributor.Email, 150, "Email");
        ValidateLength(distributor.ICardNo, 30, "ICard number");
        if (distributor.ICardValidTill is not null &&
            distributor.ICardValidTill.Value.Date < DateTime.Today)
            throw new ArgumentException("ICard valid-till date cannot be in the past.", nameof(distributor.ICardValidTill));

        return _ado.UpsertAsync(companyId, userId, new DistributorRecord(
            distributor.CustomerId,
            distributor.Name.Trim(),
            Normalize(distributor.Code),
            distributor.IsActive,
            distributor.LedgerId,
            Normalize(distributor.ProprietorName),
            Normalize(distributor.Address),
            Normalize(distributor.City),
            Normalize(distributor.PinCode),
            Normalize(distributor.StateName),
            Normalize(distributor.StateCode),
            Normalize(distributor.Gstin),
            Normalize(distributor.Pan),
            Normalize(distributor.Mobile),
            Normalize(distributor.Email),
            Normalize(distributor.PhotoPath),
            Normalize(distributor.ICardNo),
            distributor.ICardValidTill));
    }

    public async Task DeactivateAsync(int companyId, int userId, int customerId)
    {
        var distributor = await GetAsync(companyId, customerId)
            ?? throw new InvalidOperationException("Distributor was not found.");
        await UpsertAsync(companyId, userId, distributor with { IsActive = false });
    }

    private static void ValidateLength(string? value, int maxLength, string label)
    {
        if (value is not null && value.Trim().Length > maxLength)
            throw new ArgumentException($"{label} cannot exceed {maxLength} characters.", label);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DistributorInfo Map(DistributorRecord record) => new(
        record.CustomerId, record.Name, record.Code, record.IsActive, record.LedgerId,
        record.ProprietorName, record.Address, record.City, record.PinCode, record.StateName,
        record.StateCode, record.Gstin, record.Pan, record.Mobile, record.Email, record.PhotoPath,
        record.ICardNo, record.ICardValidTill);
}
