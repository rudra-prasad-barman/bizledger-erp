namespace BizLayer.AppModel;

public sealed record PartnerInfo(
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

public sealed record PartnerOptionInfo(int Id, string Code, string Name);
public sealed record PartnerBankOptionInfo(int Id, string Name, int LedgerId);
public sealed record PartnerPaymentOptionInfo(int Id, string Name, int LedgerId, string Type);

public sealed record PartnerInvestmentInfo(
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
