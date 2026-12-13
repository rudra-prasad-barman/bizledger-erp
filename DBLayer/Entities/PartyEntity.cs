namespace DBLayer.Entities;

public sealed record PartyEntity(
    int PartyId,
    string PartyType,
    string Name,
    string? Code,
    bool IsActive,
    int LedgerId,
    string? ProprietorName,
    string? Address,
    string? BillingAddress,
    string? ShippingAddress,
    string? City,
    string? PinCode,
    string? StateName,
    string? StateCode,
    string? Gstin,
    string? Pan,
    string? Mobile,
    string? Email,
    decimal CreditLimit,
    int CreditDays,
    string? BankName,
    string? AccountNo,
    string? Ifsc,
    string? Upi,
    int? StateId = null,
    int? DistrictId = null,
    string? DistrictName = null);

public sealed record PartyLocationEntity(int Id, string Name, string? Code = null);
