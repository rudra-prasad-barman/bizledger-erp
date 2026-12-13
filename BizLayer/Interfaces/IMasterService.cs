using DBLayer.Entities;

namespace BizLayer.Interfaces;
public interface IMasterService
{
    Task<IReadOnlyList<LedgerRecord>> LedgersAsync(int companyId);
    Task<IReadOnlyList<IdNameRecord>> GroupsAsync(int companyId);
    Task<IReadOnlyList<IdNameRecord>> LedgerOptionsAsync(int companyId);
    Task<IReadOnlyList<CostCenterRecord>> CostCentersAsync(int companyId);
    Task<IReadOnlyList<TaxRateRecord>> TaxRatesAsync(int companyId);
    Task<IReadOnlyList<PaymentModeRecord>> PaymentModesAsync(int companyId);
    Task<IReadOnlyList<BankRecord>> BanksAsync(int companyId);
    Task SaveLedgerAsync(int companyId,int userId,int? id,string name,int groupId,decimal opening,string type,bool active,
        string? alias, bool maintainBillByBill, string? mailingAddress, string? country, string? stateName,
        string? pincode, string? panNo, string? registrationType, string? gstinUin,
        string? bankAccountHolder, string? bankAccountNo, string? bankIfsc, string? bankName,
        string? bankBranch, string? phoneNo, string? email);
    Task SaveCostCenterAsync(int companyId,int userId,int? id,string name,int? parent,bool active);
    Task SavePaymentModeAsync(int companyId,int userId,int? id,string name,string modeType,int ledgerId,int displayOrder,bool active);
    Task SaveTaxAsync(int companyId,int userId,int? id,string label,decimal gst,decimal cgst,decimal sgst,decimal igst,bool active);
    Task SaveBankAsync(int companyId,int userId,int? id,string bank,string? branch,string? account,string? ifsc,string? upi,string? type,int ledger,bool defaulted,bool active);
}
