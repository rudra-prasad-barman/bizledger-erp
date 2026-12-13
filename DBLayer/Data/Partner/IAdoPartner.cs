namespace DBLayer.Data.Partner;

using DBLayer.Entities;

public interface IAdoPartner
{
    Task<IReadOnlyList<PartnerRecord>> SearchAsync(int companyId, string? search);
    Task<PartnerRecord?> GetAsync(int companyId, int partnerId);
    Task<IReadOnlyList<PartnerOptionRecord>> PartnerOptionsAsync(int companyId);
    Task<IReadOnlyList<PartnerBankOptionRecord>> BankOptionsAsync(int companyId, string? bcode);
    Task<IReadOnlyList<PartnerPaymentOptionRecord>> PaymentModeOptionsAsync(int companyId);
    Task<IReadOnlyList<PartnerInvestmentRecord>> InvestmentsAsync(
        int companyId, DateTime? from, DateTime? to, int? partnerId, string? bcode);
    Task<int> UpsertAsync(int companyId, int userId, PartnerRecord partner);
    Task DeactivateAsync(int companyId, int userId, int partnerId);
    Task<long> PostInvestmentAsync(int companyId, int userId, int partnerId, DateTime date,
        decimal amount, int? paymentModeId, int? bankAccountId, string? remarks, string bcode);
}
