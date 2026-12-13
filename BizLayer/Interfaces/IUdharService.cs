using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IUdharService
{
    Task<IReadOnlyList<UdharPartyInfo>> PendingPartiesAsync(int companyId, string settlementType);
    Task<IReadOnlyList<UdharBillInfo>> PendingBillsAsync(
        int companyId, string settlementType, int partyId);
    Task<long> SettleAsync(int companyId, int userId, UdharSettlementDraft draft);
}
