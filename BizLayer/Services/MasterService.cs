using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;
public sealed class MasterService : IMasterService
{
    private readonly MasterRepository _repo;
    public MasterService(MasterRepository repo){_repo=repo;}
    public Task<IReadOnlyList<LedgerRecord>> LedgersAsync(int c)=>_repo.LedgersAsync(c);
    public Task<IReadOnlyList<IdNameRecord>> GroupsAsync(int c)=>_repo.GroupsAsync(c);
    public Task<IReadOnlyList<IdNameRecord>> LedgerOptionsAsync(int c)=>_repo.LedgerOptionsAsync(c);
    public Task<IReadOnlyList<CostCenterRecord>> CostCentersAsync(int c)=>_repo.CostCentersAsync(c);
    public Task<IReadOnlyList<TaxRateRecord>> TaxRatesAsync(int c)=>_repo.TaxRatesAsync(c);
    public Task<IReadOnlyList<PaymentModeRecord>> PaymentModesAsync(int c)=>_repo.PaymentModesAsync(c);
    public Task<IReadOnlyList<BankRecord>> BanksAsync(int c)=>_repo.BanksAsync(c);
    public Task SaveLedgerAsync(int c,int u,int? id,string name,int g,decimal o,string t,bool a,
        string? alias, bool maintainBillByBill, string? mailingAddress, string? country, string? stateName,
        string? pincode, string? panNo, string? registrationType, string? gstinUin,
        string? bankAccountHolder, string? bankAccountNo, string? bankIfsc, string? bankName,
        string? bankBranch, string? phoneNo, string? email) =>
        _repo.SaveLedgerAsync(c,u,id,name,g,o,t,a,alias,maintainBillByBill,mailingAddress,country,stateName,
            pincode,panNo,registrationType,gstinUin,bankAccountHolder,bankAccountNo,bankIfsc,bankName,
            bankBranch,phoneNo,email);
    public Task SaveCostCenterAsync(int c,int u,int? id,string name,int? p,bool a)=>_repo.SaveCostCenterAsync(c,u,id,name,p,a);
    public Task SavePaymentModeAsync(int c,int u,int? id,string name,string t,int l,int o,bool a)=>_repo.SavePaymentModeAsync(c,u,id,name,t,l,o,a);
    public Task SaveTaxAsync(int c,int u,int? id,string l,decimal gst,decimal cgst,decimal sgst,decimal igst,bool a)=>_repo.SaveTaxAsync(c,u,id,l,gst,cgst,sgst,igst,a);
    public Task SaveBankAsync(int c,int u,int? id,string b,string? br,string? ac,string? ifsc,string? upi,string? type,int l,bool d,bool a)=>_repo.SaveBankAsync(c,u,id,b,br,ac,ifsc,upi,type,l,d,a);
}
