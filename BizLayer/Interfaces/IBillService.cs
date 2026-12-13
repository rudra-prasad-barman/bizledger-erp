using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IBillService
{
    Task<(IReadOnlyList<BillListRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string billType, string? search, int start, int length, string? bcode);
    Task<IReadOnlyList<BillPartyOption>> PartiesAsync(int companyId, string billType);
    Task<IReadOnlyList<BillItemOption>> ItemsAsync(
        int companyId, string? bcode, bool includeInactive = false);
    Task<BillFormOptions> FormOptionsAsync(int companyId, string? bcode);
    Task<IReadOnlyList<BillReturnSource>> ReturnSourcesAsync(
        int companyId, string returnType, int partyId, string bCode);
    Task<IReadOnlyList<BillReturnLine>> ReturnLinesAsync(
        int companyId, string returnType, int partyId, long originalVoucherId, string bCode);
    Task<BillPostResult> PostAsync(int companyId, int userId, BillDraft draft);
    Task UpdateDispatchAsync(
        int companyId, long voucherId, string billType,
        BillDispatchDraft dispatch);
    Task<BillInvoice?> GetInvoiceAsync(int companyId, long voucherId);
}
