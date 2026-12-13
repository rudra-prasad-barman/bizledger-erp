using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.AppModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Parties.Controllers;

[Area("Parties")]
[Authorize]
public sealed class PartyController : Controller
{
    private readonly IPartyService _service;
    public PartyController(IPartyService service){_service=service;}

    [HttpGet][RequireMenuAccess("party", MenuAccessOperation.View)] public IActionResult Index(string partyType="CUSTOMER")
    {
        ViewBag.PartyType=partyType=="VENDOR"?"VENDOR":"CUSTOMER";
        return View();
    }
    [HttpPost][RequireMenuAccess("party", MenuAccessOperation.View)] public async Task<IActionResult> Data(string partyType,int draw,int start,int length)
    {
        if(!TryIdentity(out var companyId,out _)) return Forbid();
        var search=Request.Form["search[value]"].FirstOrDefault();
        var result=await _service.SearchAsync(companyId,partyType=="VENDOR"?"VENDOR":"CUSTOMER",search,start,length);
        return Json(new{
            draw,
            recordsTotal=result.Total,
            recordsFiltered=result.Filtered,
            data=result.Items.Select(x=>new{
                x.PartyId,x.PartyType,x.Name,x.Code,x.IsActive,x.City,x.StateName,x.Mobile,x.Email
            })
        });
    }
    [HttpGet][RequireMenuAccess("party", MenuAccessOperation.Add)] public IActionResult Create(string partyType="CUSTOMER")
    {
        return View(new PartyInfo(0,partyType=="VENDOR"?"VENDOR":"CUSTOMER","",null,true,0,null,null,null,null,null,null,null,null,null,null,null,null,0,0,null,null,null,null));
    }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("party", MenuAccessOperation.Add)] public async Task<IActionResult> Create(PartyInfo model)
    {
        if(!TryIdentity(out var companyId,out var userId)) return Forbid();
        try{
            var id=await _service.CreateAsync(companyId,userId,model.PartyType,model.Name,model.Code);
            return Json(new{success=true,data=new{partyId=id,redirectUrl=$"/Parties/Party/Index?partyType={model.PartyType}"},message="Party created.",code="OK"});
        }catch(Exception ex){return Json(new{success=false,data=(object?)null,message=ex is PostgresException p?p.MessageText:ex.Message,code="PARTY_SAVE_FAILED"});}
    }

    [HttpPost("/Customer/Party/QuickCreate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("party", MenuAccessOperation.Add)]
    public Task<IActionResult> QuickCustomer(string name, string? mobile, string? gstin,
        string? state, string? city, decimal creditLimit = 0, int creditDays = 0) =>
        QuickPartyAsync("CUSTOMER", name, mobile, gstin, state, city, creditLimit, creditDays);

    [HttpPost("/Vendor/Party/QuickCreate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("party", MenuAccessOperation.Add)]
    public Task<IActionResult> QuickVendor(string name, string? mobile, string? gstin,
        string? state, string? city, decimal creditLimit = 0, int creditDays = 0) =>
        QuickPartyAsync("VENDOR", name, mobile, gstin, state, city, creditLimit, creditDays);

    private async Task<IActionResult> QuickPartyAsync(
        string partyType, string name, string? mobile, string? gstin,
        string? state, string? city, decimal creditLimit, int creditDays)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(new { success=false, message="Party name is required.", code="VALIDATION_ERROR" });
        }
        var existing = await _service.SearchAsync(companyId, partyType, name.Trim(), 0, 20);
        var match = existing.Items.FirstOrDefault(item =>
            string.Equals(item.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            return Conflict(new
            {
                success=false,
                data=new { id=match.PartyId, name=match.Name, stateCode=match.StateCode },
                message=$"Party already exists: {match.Name}",
                code="DUPLICATE_PARTY"
            });
        }
        try
        {
            var partyId = await _service.CreateAsync(companyId, userId, partyType, name.Trim(), null);
            var states = await _service.GetStatesAsync();
            var stateMatch = states.FirstOrDefault(option =>
                string.Equals(option.Name, state, StringComparison.OrdinalIgnoreCase));
            await _service.UpdateAsync(companyId, userId, new PartyInfo(
                partyId, partyType, name.Trim(), null, true, 0,
                null, partyType=="VENDOR" ? city : null,
                partyType=="CUSTOMER" ? city : null, partyType=="CUSTOMER" ? city : null,
                city, null, stateMatch?.Name, stateMatch?.Code,
                gstin, null, mobile, null,
                partyType=="CUSTOMER" ? creditLimit : 0m,
                creditDays,
                null, null, null, null,
                stateMatch?.Id));
            var created = await _service.GetAsync(companyId, partyType, partyId);
            return Json(new
            {
                success=true,
                data=new
                {
                    id=partyId,
                    name=name.Trim(),
                    state=created?.StateName,
                    stateCode=created?.StateCode,
                    mobile=created?.Mobile,
                    gstin=created?.Gstin,
                    creditLimit=created?.CreditLimit,
                    creditDays=created?.CreditDays
                },
                message="Party created.",
                code="OK"
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success=false, message=ex.Message, code="PARTY_SAVE_FAILED" });
        }
    }
    [HttpGet][RequireMenuAccess("party", MenuAccessOperation.Update)] public async Task<IActionResult> Edit(int id,string partyType="CUSTOMER")
    {
        if(!TryIdentity(out var companyId,out _)) return Forbid();
        var party=await _service.GetAsync(companyId,partyType=="VENDOR"?"VENDOR":"CUSTOMER",id);
        if(party is null)return NotFound();
        return View(party);
    }

    [HttpGet][RequireMenuAccess("party", MenuAccessOperation.View)] public async Task<IActionResult> Details(int id,string partyType="CUSTOMER")
    {
        if(!TryIdentity(out var companyId,out _)) return Forbid();
        var party=await _service.GetAsync(companyId,partyType=="VENDOR"?"VENDOR":"CUSTOMER",id);
        if(party is null)return NotFound();
        return View(party);
    }

    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("party", MenuAccessOperation.Delete)] public async Task<IActionResult> Delete(int id,string partyType)
    {
        if(!TryIdentity(out var companyId,out var userId)) return Forbid();
        var normalizedPartyType=partyType=="VENDOR"?"VENDOR":"CUSTOMER";
        var party=await _service.GetAsync(companyId,normalizedPartyType,id);
        if(party is null)return NotFound();
        if(!party.IsActive)
            return Json(new{success=true,data=new{redirectUrl=$"/Parties/Party/Index?partyType={normalizedPartyType}"},message="Party is already inactive.",code="OK"});
        try{
            await _service.UpdateAsync(companyId,userId,party with{IsActive=false});
            return Json(new{success=true,data=new{redirectUrl=$"/Parties/Party/Index?partyType={normalizedPartyType}"},message="Party marked inactive.",code="OK"});
        }catch(Exception ex){return Json(new{success=false,data=(object?)null,message=ex is PostgresException p?p.MessageText:ex.Message,code="PARTY_DELETE_FAILED"});}
    }

    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("party", MenuAccessOperation.Update)] public async Task<IActionResult> Edit(PartyInfo model)
    {
        if(!TryIdentity(out var companyId,out var userId)) return Forbid();
        try{
            await _service.UpdateAsync(companyId,userId,model);
            return Json(new{success=true,data=new{redirectUrl=$"/Parties/Party/Index?partyType={model.PartyType}"},message="Party updated.",code="OK"});
        }catch(Exception ex){return Json(new{success=false,data=(object?)null,message=ex is PostgresException p?p.MessageText:ex.Message,code="PARTY_SAVE_FAILED"});}
    }
    private bool TryIdentity(out int companyId,out int userId)
    {
        companyId=0;userId=0;
        return int.TryParse(User.FindFirstValue("companyId"),out companyId)&&int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out userId);
    }
}
