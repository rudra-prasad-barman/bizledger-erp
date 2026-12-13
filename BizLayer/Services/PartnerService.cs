using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Data.Partner;
using DBLayer.Entities;

namespace BizLayer.Services;

public sealed class PartnerService : IPartnerService
{
    private readonly IAdoPartner _ado;
    public PartnerService(IAdoPartner ado) { _ado = ado; }

    public async Task<IReadOnlyList<PartnerInfo>> SearchAsync(int companyId,string? search) =>
        (await _ado.SearchAsync(companyId,search)).Select(Map).ToArray();

    public async Task<PartnerInfo?> GetAsync(int companyId,int partnerId) =>
        (await _ado.GetAsync(companyId,partnerId)) is { } row ? Map(row) : null;

    public async Task<IReadOnlyList<PartnerOptionInfo>> PartnerOptionsAsync(int companyId) =>
        (await _ado.PartnerOptionsAsync(companyId)).Select(x=>new PartnerOptionInfo(x.Id,x.Code,x.Name)).ToArray();
    public async Task<IReadOnlyList<PartnerBankOptionInfo>> BankOptionsAsync(
        int companyId, string? bcode) =>
        (await _ado.BankOptionsAsync(companyId, bcode))
            .Select(x=>new PartnerBankOptionInfo(x.Id,x.Name,x.LedgerId)).ToArray();
    public async Task<IReadOnlyList<PartnerPaymentOptionInfo>> PaymentModeOptionsAsync(int companyId) =>
        (await _ado.PaymentModeOptionsAsync(companyId)).Select(x=>new PartnerPaymentOptionInfo(x.Id,x.Name,x.LedgerId,x.Type)).ToArray();
    public async Task<IReadOnlyList<PartnerInvestmentInfo>> InvestmentsAsync(
        int companyId,DateTime? from,DateTime? to,int? partnerId,string? bcode) =>
        (await _ado.InvestmentsAsync(companyId,from,to,partnerId,bcode)).Select(x=>new PartnerInvestmentInfo(
            x.InvestmentId,x.PartnerId,x.PartnerCode,x.PartnerName,x.InvestmentDate,x.Amount,x.BankAccountId,x.BankName,
            x.PaymentModeId,x.PaymentModeName,x.VoucherId,x.VoucherNo,x.Remarks)).ToArray();

    public Task<int> UpsertAsync(int companyId,int userId,PartnerInfo partner)
    {
        if(string.IsNullOrWhiteSpace(partner.PartnerName))
            throw new ArgumentException("Partner name is required.","PartnerName");
        if(partner.PartnerName.Trim().Length>200)
            throw new ArgumentException("Partner name cannot exceed 200 characters.","PartnerName");
        if(partner.Email is { Length: >150 }) throw new ArgumentException("Email cannot exceed 150 characters.","Email");
        if(partner.ICardValidTill is not null && partner.ICardValidTill.Value.Date<DateTime.Today)
            throw new ArgumentException("ICard valid-till date cannot be in the past.","ICardValidTill");
        return _ado.UpsertAsync(companyId,userId,new PartnerRecord(
            partner.PartnerId,partner.PartnerCode,partner.PartnerName.Trim(),Normalize(partner.FatherName),
            Normalize(partner.Address),Normalize(partner.MobileNo),Normalize(partner.Email),
            Normalize(partner.PhotoPath),Normalize(partner.ICardNo),
            partner.ICardValidTill,partner.LinkedLedgerId,partner.IsActive));
    }

    public Task DeactivateAsync(int companyId,int userId,int partnerId) =>
        _ado.DeactivateAsync(companyId,userId,partnerId);

    public Task<long> PostInvestmentAsync(int companyId,int userId,int partnerId,DateTime date,decimal amount,
        int? paymentModeId,int? bankAccountId,string? remarks,string bcode)
    {
        if(partnerId<=0) throw new ArgumentException("Select a partner.","partnerId");
        if(amount<=0) throw new ArgumentException("Investment amount must be positive.","amount");
        if(paymentModeId is null && bankAccountId is null)
            throw new ArgumentException("Select a bank or payment mode.","paymentModeId");
        return _ado.PostInvestmentAsync(
            companyId,userId,partnerId,date,amount,paymentModeId,bankAccountId,Normalize(remarks),bcode);
    }

    private static PartnerInfo Map(PartnerRecord x)=>new(x.PartnerId,x.PartnerCode,x.PartnerName,x.FatherName,x.Address,
        x.MobileNo,x.Email,x.PhotoPath,x.ICardNo,x.ICardValidTill,x.LinkedLedgerId,x.IsActive);
    private static string? Normalize(string? value)=>string.IsNullOrWhiteSpace(value)?null:value.Trim();
}
