using BizLayer.Interfaces;
using BizLayer.AppModel;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class PartyService : IPartyService
{
    private readonly PartyRepository _repository;
    public PartyService(PartyRepository repository){_repository=repository;}

    public async Task<(IReadOnlyList<PartyInfo> Items,int Total,int Filtered)> SearchAsync(
        int companyId,string partyType,string? search,int start,int length)
    {
        var result=await _repository.SearchAsync(companyId,partyType,search,start,length);
        var items=result.Items.Select(Map).ToArray();
        return (items,result.Total,result.Filtered);
    }
    public async Task<PartyInfo?> GetAsync(int companyId,string partyType,int partyId)
    {
        var item=await _repository.GetAsync(companyId,partyType,partyId);
        return item is null ? null : Map(item);
    }
    public async Task<IReadOnlyList<PartyLocationOption>> GetStatesAsync() =>
        (await _repository.GetStatesAsync())
            .Select(x => new PartyLocationOption(x.Id, x.Name, x.Code)).ToArray();

    public async Task<IReadOnlyList<PartyLocationOption>> GetDistrictsAsync(int stateId)
    {
        if (stateId <= 0) throw new ArgumentException("Select a state.", nameof(stateId));
        return (await _repository.GetDistrictsAsync(stateId))
            .Select(x => new PartyLocationOption(x.Id, x.Name)).ToArray();
    }
    public async Task<int> CreateAsync(int companyId,int userId,string partyType,string name,string? code)
    {
        if(partyType!="CUSTOMER"&&partyType!="VENDOR") throw new ArgumentException("Invalid party type.");
        if(string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Party name is required.");
        return await _repository.CreateAsync(companyId,userId,partyType,name.Trim(),code?.Trim());
    }
    public async Task<int> CreateAsync(int companyId,int userId,PartyInfo party)
    {
        if (party.PartyType != "CUSTOMER") throw new ArgumentException("Only customers can be created here.");
        if (string.IsNullOrWhiteSpace(party.Name)) throw new ArgumentException("Customer name is required.");
        if (string.IsNullOrWhiteSpace(party.Mobile)) throw new ArgumentException("Mobile number is required.");
        BizLayer.Validation.TaxIdValidator.EnsureValid(party.Gstin, party.Pan);
        if (party.StateId is not > 0 || party.DistrictId is not > 0)
            throw new ArgumentException("Choose a state and district.");
        var entity = new PartyEntity(
            0, party.PartyType, party.Name.Trim(), party.Code?.Trim(), party.IsActive, 0,
            null, null, party.BillingAddress, party.ShippingAddress, party.City, party.PinCode,
            null, null, party.Gstin, party.Pan, party.Mobile.Trim(), party.Email,
            party.CreditLimit, party.CreditDays, null, null, null, null,
            party.StateId, party.DistrictId, null);
        return await _repository.CreateAsync(companyId, userId, entity);
    }
    public async Task UpdateAsync(int companyId,int userId,PartyInfo party)
    {
        if(string.IsNullOrWhiteSpace(party.Name)) throw new ArgumentException("Party name is required.");
        if(party.CreditLimit<0) throw new ArgumentException("Credit limit cannot be negative.");
        if(party.CreditDays<0) throw new ArgumentException("Credit days cannot be negative.");
        BizLayer.Validation.TaxIdValidator.EnsureValid(party.Gstin, party.Pan);
        await _repository.UpdateAsync(companyId,userId,new PartyEntity(
            party.PartyId,party.PartyType,party.Name.Trim(),party.Code?.Trim(),party.IsActive,party.LedgerId,
            party.ProprietorName,party.Address,party.BillingAddress,party.ShippingAddress,party.City,
            party.PinCode,party.StateName,party.StateCode,party.Gstin,party.Pan,party.Mobile,party.Email,
            party.CreditLimit,party.CreditDays,party.BankName,party.AccountNo,party.Ifsc,party.Upi,
            party.StateId,party.DistrictId,party.DistrictName),
            party.CreditLimit,party.CreditDays);
    }
    private static PartyInfo Map(PartyEntity x)=>new(
        x.PartyId,x.PartyType,x.Name,x.Code,x.IsActive,x.LedgerId,x.ProprietorName,x.Address,
        x.BillingAddress,x.ShippingAddress,x.City,x.PinCode,x.StateName,x.StateCode,x.Gstin,x.Pan,
        x.Mobile,x.Email,x.CreditLimit,x.CreditDays,x.BankName,x.AccountNo,x.Ifsc,x.Upi,
        x.StateId,x.DistrictId,x.DistrictName);
}
