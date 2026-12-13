using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IPartnerService
{
    Task<IReadOnlyList<PartnerInfo>> SearchAsync(int companyId, string? search);
    Task<PartnerInfo?> GetAsync(int companyId, int partnerId);
    Task<IReadOnlyList<PartnerOptionInfo>> PartnerOptionsAsync(int companyId);
    Task<IReadOnlyList<PartnerBankOptionInfo>> BankOptionsAsync(int companyId, string? bcode);
    Task<IReadOnlyList<PartnerPaymentOptionInfo>> PaymentModeOptionsAsync(int companyId);
    Task<IReadOnlyList<PartnerInvestmentInfo>> InvestmentsAsync(
        int companyId, DateTime? from, DateTime? to, int? partnerId, string? bcode);
    Task<int> UpsertAsync(int companyId, int userId, PartnerInfo partner);
    Task DeactivateAsync(int companyId, int userId, int partnerId);
    Task<long> PostInvestmentAsync(int companyId, int userId, int partnerId, DateTime date, decimal amount,
        int? paymentModeId, int? bankAccountId, string? remarks, string bcode);
}
