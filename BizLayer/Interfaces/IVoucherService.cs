using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IVoucherService
{
    Task<(IReadOnlyList<VoucherRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string voucherType, string? search, int start, int length, string? bcode);
    Task<VoucherOptions> OptionsAsync(int companyId, string voucherType, string? bcode);
    Task<QuickVoucherOptions> QuickOptionsAsync(int companyId, string voucherType, string? bcode);
    Task<long> PostQuickVoucherAsync(int companyId, int userId, QuickVoucherDraft draft);
    Task<long> PostSettlementAsync(int companyId, int userId, SettlementDraft draft);
    Task<long> PostJournalAsync(int companyId, int userId, JournalDraft draft);
    Task<long> PostContraAsync(int companyId, int userId, ContraDraft draft);
    Task CancelAsync(
        int companyId, int userId, long voucherId, string expectedVoucherType, string? reason, string? bcode);
}
