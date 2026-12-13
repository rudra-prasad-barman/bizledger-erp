namespace DBLayer.Entities;

public sealed record PartnerRecord(
    int PartnerId,
    string PartnerCode,
    string PartnerName,
    string? FatherName,
    string? Address,
    string? MobileNo,
    string? Email,
    string? PhotoPath,
    string? ICardNo,
    DateTime? ICardValidTill,
    int LinkedLedgerId,
    bool IsActive);

public sealed record PartnerOptionRecord(int Id, string Code, string Name);
public sealed record PartnerBankOptionRecord(int Id, string Name, int LedgerId);
public sealed record PartnerPaymentOptionRecord(int Id, string Name, int LedgerId, string Type);

public sealed record PartnerInvestmentRecord(
    long InvestmentId,
    int PartnerId,
    string PartnerCode,
    string PartnerName,
    DateTime InvestmentDate,
    decimal Amount,
    int? BankAccountId,
    string? BankName,
    int? PaymentModeId,
    string? PaymentModeName,
    long? VoucherId,
    string? VoucherNo,
    string? Remarks);
