namespace DBLayer.Entities;

public sealed record VendorRecord(
    int VendorId,
    string Name,
    string? Code,
    bool IsActive,
    int LedgerId,
    string? ProprietorName,
    string? Address,
    string? City,
    string? PinCode,
    string? StateName,
    string? StateCode,
    string? Gstin,
    string? Pan,
    string? Mobile,
    string? Email,
    string? BankName,
    string? AccountNo,
    string? Ifsc,
    string? Upi,
    int CreditDays,
    string? PhotoPath);
