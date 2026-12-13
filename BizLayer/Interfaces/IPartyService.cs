using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IPartyService
{
    Task<(IReadOnlyList<PartyInfo> Items,int Total,int Filtered)> SearchAsync(
        int companyId,string partyType,string? search,int start,int length);
    Task<PartyInfo?> GetAsync(int companyId,string partyType,int partyId);
    Task<IReadOnlyList<PartyLocationOption>> GetStatesAsync();
    Task<IReadOnlyList<PartyLocationOption>> GetDistrictsAsync(int stateId);
    Task<int> CreateAsync(int companyId,int userId,string partyType,string name,string? code);
    Task<int> CreateAsync(int companyId,int userId,PartyInfo party);
    Task UpdateAsync(int companyId,int userId,PartyInfo party);
}
