namespace BizLayer.AppModel;

public sealed record DistributorInfo(
    int CustomerId,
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
    string? PhotoPath,
    string? ICardNo,
    DateTime? ICardValidTill);
