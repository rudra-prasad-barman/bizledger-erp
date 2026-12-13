using BizLayer.Interfaces;
using BizLayer.AppModel;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class CompanySetupService : ICompanySetupService
{
    private readonly CompanyRepository _companyRepository;
    private readonly MenuAccessCache? _menuAccessCache;

    public CompanySetupService(CompanyRepository companyRepository, MenuAccessCache? menuAccessCache = null)
    {
        _companyRepository = companyRepository;
        _menuAccessCache = menuAccessCache;
    }

    public async Task<CompanyProfileInput?> GetCompanyProfileAsync(int companyId)
    {
        var profile = await _companyRepository.GetProfileAsync(companyId);
        return profile is null ? null : Map(profile);
    }

    public Task<string?> GetCompanyQrPathAsync(int companyId) =>
        _companyRepository.GetCompanyQrPathAsync(companyId);

    public Task UpdateCompanyQrPathAsync(int companyId, int userId, string? qrPath) =>
        _companyRepository.UpdateCompanyQrPathAsync(companyId, userId, qrPath);

    public async Task<IReadOnlyList<FinancialYearInfo>> GetFinancialYearsAsync(int companyId)
    {
        var years = await _companyRepository.GetFinancialYearsAsync(companyId);
        return years.Select(year => new FinancialYearInfo(
            year.FinancialYearId, year.Label, year.StartDate, year.EndDate,
            year.IsClosed, year.IsCurrent)).ToArray();
    }

    public async Task UpdateCompanyProfileAsync(int companyId, int userId, CompanyProfileInput profile)
    {
        if (string.IsNullOrWhiteSpace(profile.CompanyName))
        {
            throw new ArgumentException("Company name is required.", nameof(profile));
        }

        if (profile.Gstin is { Length: not 15 })
        {
            throw new ArgumentException("GSTIN must contain exactly 15 characters.", nameof(profile));
        }
        if (profile.Pan is { Length: not 10 })
        {
            throw new ArgumentException("PAN must contain exactly 10 characters.", nameof(profile));
        }
        if (profile.StateCode is { Length: not 2 })
        {
            throw new ArgumentException("State code must contain exactly 2 characters.", nameof(profile));
        }

        await _companyRepository.UpdateProfileAsync(companyId, userId, new CompanyProfileRecord(
            profile.CompanyName.Trim(), profile.MailingName, profile.ShortName, profile.Address,
            profile.Country, profile.Pincode, profile.TelephoneNo, profile.FaxNo, profile.Email, profile.OwnerName,
            profile.MobileNumber, profile.EstablishDate, profile.BusinessType, profile.Gstin, profile.Pan,
            profile.StateName, profile.StateCode, profile.Website, profile.Signatory, profile.InvoiceFooter,
            profile.Cin, profile.Fssai, profile.FinancialYearFrom, profile.BooksBeginningFrom,
            profile.MaintainAccounts, profile.MaintainInventory, profile.MaintainGodowns,
            profile.ShopMode, profile.ShowSimpleMeanings));
        // Shop mode changes which menus are shown.
        _menuAccessCache?.Clear();
    }

    public async Task CreateFinancialYearAsync(
        int companyId, int userId, string label, DateTime startDate, DateTime endDate)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("Financial year label is required.", nameof(label));
        }
        if (endDate.Date <= startDate.Date)
        {
            throw new ArgumentException("Financial year end date must be after its start date.", nameof(endDate));
        }

        await _companyRepository.CreateFinancialYearAsync(
            companyId, userId, label.Trim(), startDate.Date, endDate.Date);
    }

    private static CompanyProfileInput Map(CompanyProfileRecord profile) => new(
        profile.CompanyName, profile.MailingName, profile.ShortName, profile.Address,
        profile.Country, profile.Pincode, profile.TelephoneNo, profile.FaxNo,
        profile.Email, profile.OwnerName,
        profile.MobileNumber, profile.EstablishDate, profile.BusinessType, profile.Gstin, profile.Pan,
        profile.StateName, profile.StateCode, profile.Website, profile.Signatory, profile.InvoiceFooter,
        profile.Cin, profile.Fssai, profile.FinancialYearFrom, profile.BooksBeginningFrom,
        profile.MaintainAccounts, profile.MaintainInventory, profile.MaintainGodowns,
        profile.ShopMode, profile.ShowSimpleMeanings);
}
