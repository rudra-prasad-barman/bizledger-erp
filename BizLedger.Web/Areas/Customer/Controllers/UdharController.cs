using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize]
public sealed class UdharController : Controller
{
    private readonly IUdharService _service;
    private readonly IMasterService _masterService;
    private readonly ILogger<UdharController> _logger;

    public UdharController(
        IUdharService service,
        IMasterService masterService,
        ILogger<UdharController> logger)
    {
        _service = service;
        _masterService = masterService;
        _logger = logger;
    }

    [HttpGet("/Customer/Udhar/Index")]
    [RequireMenuAccess("customer-udhar", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        var parties = await _service.PendingPartiesAsync(companyId, "RECEIPT");
        var paymentModes = await _masterService.PaymentModesAsync(companyId);
        var banks = await _masterService.BanksAsync(companyId);
        return View("~/Views/Shared/Udhar/Index.cshtml", new UdharPageViewModel
        {
            Title = "Customer Udhar - Money to Receive",
            PartyLabel = "Customer",
            SettlementLabel = "Receipt",
            SettlementType = "RECEIPT",
            BillsUrl = "/Customer/Udhar/Bills",
            PartyQueryName = "customerId",
            SubmitUrl = "/Customer/Udhar/Collect",
            SubmitButtonText = "Collect payment",
            Parties = parties,
            PaymentModes = paymentModes
                .Where(mode => mode.IsActive)
                .Select(mode => new UdharPaymentOptionViewModel(mode.Id, mode.Name, mode.ModeType))
                .ToArray(),
            Banks = banks
                .Where(bank => bank.IsActive)
                .Select(bank => new UdharBankOptionViewModel(
                    bank.Id,
                    string.Join(" - ", new[] { bank.BankName, bank.AccountNo }
                        .Where(value => !string.IsNullOrWhiteSpace(value))),
                    bank.IsDefault))
                .ToArray()
        });
    }

    [HttpGet("/Customer/Udhar/Data")]
    [RequireMenuAccess("customer-udhar", MenuAccessOperation.View)]
    public async Task<IActionResult> Data()
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        return Json(new { parties = await _service.PendingPartiesAsync(companyId, "RECEIPT") });
    }

    [HttpGet("/Customer/Udhar/Bills")]
    [RequireMenuAccess("customer-udhar", MenuAccessOperation.View)]
    public async Task<IActionResult> Bills(int customerId)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        try
        {
            return Json(new { bills = await _service.PendingBillsAsync(companyId, "RECEIPT", customerId) });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpPost("/Customer/Udhar/Collect")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("customer-udhar", MenuAccessOperation.Add)]
    public async Task<IActionResult> Collect([FromBody] UdharSettlementViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the collection details."
            });
        }

        try
        {
            var voucherId = await _service.SettleAsync(companyId, userId, new UdharSettlementDraft(
                "RECEIPT", model.Date, model.PartyId,
                model.Allocations.Select(item => new UdharAllocationDraft(item.BillVoucherId, item.Amount)).ToArray(),
                model.PaymentSplits.Select(item => new UdharPaymentSplitDraft(
                    item.PaymentModeId, item.BankAccountId, item.Amount, item.ReferenceNo)).ToArray(),
                model.Narration));
            return Json(new { success = true, voucherId, message = "Customer Udhar collected." });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Customer Udhar collection failed for company {CompanyId}", companyId);
            return StatusCode(DbErrorMessage.IsBusinessRule(exception) ? StatusCodes.Status400BadRequest : StatusCodes.Status500InternalServerError,
                new { success = false, message = DbErrorMessage.For(exception, "The collection could not be posted.") });
        }
    }

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
