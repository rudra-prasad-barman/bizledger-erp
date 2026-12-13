using System.Security.Claims;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Master.Controllers;

[Area("Master")]
[Authorize]
public sealed class MastersController : Controller
{
    private readonly IMasterService _service;
    public MastersController(IMasterService service){_service=service;}
    [HttpGet][RequireMenuAccess("master", MenuAccessOperation.View)] public async Task<IActionResult> Index(string section = "ledger")
    {
        section = section.ToLowerInvariant();
        if (section is not ("ledger" or "cost" or "tax" or "payment" or "bank"))
        {
            return BadRequest();
        }

        if(!TryIdentity(out var c,out _)) return Forbid();
        ViewBag.ActiveSection = section;
        ViewBag.PageTitle = section switch
        {
            "ledger" => "Ledger Master",
            "cost" => "Cost Centre Master",
            "tax" => "Tax Rate Master",
            "payment" => "Payment Mode Master",
            "bank" => "Bank Account Master",
            _ => throw new InvalidOperationException("Unsupported master section.")
        };
        ViewBag.Groups=await _service.GroupsAsync(c);
        ViewBag.Ledgers=await _service.LedgerOptionsAsync(c);
        ViewBag.CostCenters=await _service.CostCentersAsync(c);
        ViewBag.LedgersData=await _service.LedgersAsync(c);
        ViewBag.TaxRates=await _service.TaxRatesAsync(c);
        ViewBag.PaymentModes=await _service.PaymentModesAsync(c);
        ViewBag.Banks=await _service.BanksAsync(c);
        return View();
    }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("master", MenuAccessOperation.AddOrUpdate)] public async Task<IActionResult> Ledger(
        int? id,string name,int groupId,decimal opening,string openingType,bool isActive,
        string? alias,bool maintainBillByBill=false,string? mailingAddress=null,string? country=null,
        string? stateName=null,string? pincode=null,string? panNo=null,string? registrationType=null,
        string? gstinUin=null,string? bankAccountHolder=null,string? bankAccountNo=null,string? bankIfsc=null,
        string? bankName=null,string? bankBranch=null,string? phoneNo=null,string? email=null)
    { if(!TryIdentity(out var c,out var u)) return Forbid(); try {await _service.SaveLedgerAsync(c,u,id,name,groupId,opening,openingType,isActive,
        alias,maintainBillByBill,mailingAddress,country,stateName,pincode,panNo,registrationType,gstinUin,
        bankAccountHolder,bankAccountNo,bankIfsc,bankName,bankBranch,phoneNo,email); return OkJson("Ledger saved.");}catch(Exception ex){return BadJson(ex);} }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("master", MenuAccessOperation.AddOrUpdate)] public async Task<IActionResult> CostCenter(int? id,string name,int? parentId,bool isActive=true)
    { if(!TryIdentity(out var c,out var u)) return Forbid(); try {await _service.SaveCostCenterAsync(c,u,id,name,parentId,isActive); return OkJson("Cost centre saved.");}catch(Exception ex){return BadJson(ex);} }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("master", MenuAccessOperation.AddOrUpdate)] public async Task<IActionResult> PaymentMode(int? id,string name,string modeType,int ledgerId,int displayOrder=0,bool isActive=true)
    { if(!TryIdentity(out var c,out var u)) return Forbid(); try {await _service.SavePaymentModeAsync(c,u,id,name,modeType,ledgerId,displayOrder,isActive); return OkJson("Payment mode saved.");}catch(Exception ex){return BadJson(ex);} }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("master", MenuAccessOperation.AddOrUpdate)] public async Task<IActionResult> TaxRate(int? id,string label,decimal gst,decimal cgst,decimal sgst,decimal igst,bool isActive=true)
    { if(gst<0||gst>100||cgst<0||cgst>100||sgst<0||sgst>100||igst<0||igst>100) return Json(new{success=false,data=(object?)null,message="GST rates must be between 0 and 100 percent.",code="VALIDATION_ERROR"});
      if(!TryIdentity(out var c,out var u)) return Forbid(); try {await _service.SaveTaxAsync(c,u,id,label,gst,cgst,sgst,igst,isActive); return OkJson("Tax rate saved.");}catch(Exception ex){return BadJson(ex);} }
    [HttpPost][ValidateAntiForgeryToken][RequireMenuAccess("master", MenuAccessOperation.AddOrUpdate)] public async Task<IActionResult> Bank(int? id,string bankName,string? branchName,string? accountNo,string? ifscCode,string? upiId,string? bankAccountType,int linkedLedgerId,bool isDefault,bool isActive=true)
    { if(!TryIdentity(out var c,out var u)) return Forbid(); try {await _service.SaveBankAsync(c,u,id,bankName,branchName,accountNo,ifscCode,upiId,bankAccountType,linkedLedgerId,isDefault,isActive); return OkJson("Bank account saved.");}catch(Exception ex){return BadJson(ex);} }
    private bool TryIdentity(out int c,out int u){c=0;u=0;return int.TryParse(User.FindFirstValue("companyId"),out c)&&int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out u);}
    private JsonResult OkJson(string message)=>Json(new{success=true,data=(object?)null,message,code="OK"});
    private JsonResult BadJson(Exception ex)=>Json(new{success=false,data=(object?)null,message=ex is PostgresException p?p.MessageText:ex.Message,code="MASTER_SAVE_FAILED"});
}
