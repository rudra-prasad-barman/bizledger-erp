using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Data.Vendor;
using DBLayer.Entities;

namespace BizLayer.Services;

public sealed class VendorService : IVendorService
{
    private readonly IAdoVendor _ado;

    public VendorService(IAdoVendor ado)
    {
        _ado = ado;
    }

    public async Task<IReadOnlyList<VendorInfo>> SearchAsync(int companyId, string? search) =>
        (await _ado.SearchAsync(companyId, search)).Select(Map).ToArray();

    public async Task<VendorInfo?> GetAsync(int companyId, int vendorId) =>
        (await _ado.GetAsync(companyId, vendorId)) is { } record ? Map(record) : null;

    public Task<int> UpsertAsync(int companyId, int userId, VendorInfo vendor)
    {
        if (string.IsNullOrWhiteSpace(vendor.Name))
            throw new ArgumentException("Vendor name is required.", nameof(vendor.Name));
        ValidateLength(vendor.Name, 200, "Vendor name");
        ValidateLength(vendor.ProprietorName, 150, "Proprietor name");
        ValidateLength(vendor.City, 80, "City");
        ValidateLength(vendor.PinCode, 10, "PIN code");
        ValidateLength(vendor.StateName, 60, "State");
        ValidateLength(vendor.StateCode, 2, "State code");
        ValidateLength(vendor.Gstin, 15, "GSTIN");
        ValidateLength(vendor.Pan, 10, "PAN");
        BizLayer.Validation.TaxIdValidator.EnsureValid(vendor.Gstin, vendor.Pan);
        ValidateLength(vendor.Mobile, 30, "Mobile");
        ValidateLength(vendor.Email, 150, "Email");
        ValidateLength(vendor.BankName, 100, "Bank name");
        ValidateLength(vendor.AccountNo, 30, "Account number");
        ValidateLength(vendor.Ifsc, 11, "IFSC");
        ValidateLength(vendor.Upi, 100, "UPI");
        if (vendor.CreditDays < 0)
            throw new ArgumentException("Credit days cannot be negative.", nameof(vendor.CreditDays));

        return _ado.UpsertAsync(companyId, userId, new VendorRecord(
            vendor.VendorId,
            vendor.Name.Trim(),
            vendor.Code,
            vendor.IsActive,
            vendor.LedgerId,
            Normalize(vendor.ProprietorName),
            Normalize(vendor.Address),
            Normalize(vendor.City),
            Normalize(vendor.PinCode),
            Normalize(vendor.StateName),
            Normalize(vendor.StateCode),
            Normalize(vendor.Gstin),
            Normalize(vendor.Pan),
            Normalize(vendor.Mobile),
            Normalize(vendor.Email),
            Normalize(vendor.BankName),
            Normalize(vendor.AccountNo),
            Normalize(vendor.Ifsc),
            Normalize(vendor.Upi),
            vendor.CreditDays,
            Normalize(vendor.PhotoPath)));
    }

    public async Task DeactivateAsync(int companyId, int userId, int vendorId)
    {
        var vendor = await GetAsync(companyId, vendorId)
            ?? throw new InvalidOperationException("Vendor was not found.");
        await UpsertAsync(companyId, userId, vendor with { IsActive = false });
    }

    private static void ValidateLength(string? value, int maxLength, string label)
    {
        if (value is not null && value.Trim().Length > maxLength)
            throw new ArgumentException($"{label} cannot exceed {maxLength} characters.", label);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static VendorInfo Map(VendorRecord record) => new(
        record.VendorId, record.Name, record.Code, record.IsActive, record.LedgerId,
        record.ProprietorName, record.Address, record.City, record.PinCode, record.StateName,
        record.StateCode, record.Gstin, record.Pan, record.Mobile, record.Email, record.BankName,
        record.AccountNo, record.Ifsc, record.Upi, record.CreditDays, record.PhotoPath);
}
