namespace DBLayer.Entities;

public sealed record LedgerRecord(int Id, string Name, int GroupId, string GroupName, decimal Opening, string OpeningType, bool IsActive, bool IsSystem);
public sealed record CostCenterRecord(int Id, string Name, int? ParentId, bool IsActive);
public sealed record TaxRateRecord(int Id, string Label, decimal Gst, decimal Cgst, decimal Sgst, decimal Igst, bool IsActive);
public sealed record PaymentModeRecord(int Id, string Name, int LedgerId, string LedgerName, bool IsActive, int DisplayOrder, string? ModeType = null);
public sealed record BankRecord(int Id, string BankName, string? Branch, string? AccountNo, string? Ifsc, string? Upi, string? AccountType, int LedgerId, string LedgerName, bool IsDefault, bool IsActive);
public sealed record IdNameRecord(int Id, string Name);
