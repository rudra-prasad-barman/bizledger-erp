using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using BizLedger.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Billing.Controllers;

[Area("Billing")]
[Authorize]
public sealed class BillController : Controller
{
    private readonly IBillService _service;
    private readonly IVoucherService _voucherService;
    private readonly ICompanySetupService _companySetupService;
    private readonly IGstConfigurationService _gstConfigurationService;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<BillController> _logger;
    private readonly IReportExportService _exportService;
    private readonly IBranchContextService _branchContextService;
    private readonly IItemService _itemService;
    private readonly IUnitService _unitService;
    private readonly IPartyService _partyService;

    public BillController(IBillService service, IVoucherService voucherService,
        ICompanySetupService companySetupService, IGstConfigurationService gstConfigurationService,
        IWebHostEnvironment environment,
        IReportExportService exportService,
        ILogger<BillController> logger,
        IBranchContextService branchContextService,
        IItemService itemService,
        IUnitService unitService,
        IPartyService partyService)
    {
        _service = service;
        _voucherService = voucherService;
        _companySetupService = companySetupService;
        _gstConfigurationService = gstConfigurationService;
        _environment = environment;
        _logger = logger;
        _exportService = exportService;
        _branchContextService = branchContextService;
        _itemService = itemService;
        _unitService = unitService;
        _partyService = partyService;
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(
        string billType = "SALE", string? menu = null, string? bCode = null)
    {
        if (billType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN"))
        {
            return BadRequest();
        }

        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            ViewBag.BranchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        ViewBag.BillType = billType;
        ViewBag.CompanyName = User.FindFirstValue("company") ?? "Company";
        ViewBag.CompanyQrPath = CompanyQrAsset.SafePath(
            companyId, await _companySetupService.GetCompanyQrPathAsync(companyId));
        ViewBag.MenuAlias = string.Equals(menu, "Bill of Supply with e-Way Bill", StringComparison.OrdinalIgnoreCase)
            ? "Bill of Supply with e-Way Bill"
            : null;
        return View();
    }

    [HttpPost]
    [RequireMenuAccess("bill", MenuAccessOperation.View)]
    public async Task<IActionResult> Data(
        string billType, int draw, int start, int length, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            var search = Request.Form["search[value]"].FirstOrDefault();
            var result = await _service.SearchAsync(
                companyId, billType, search, start, length, branchContext.BCode);
            return Json(new
            {
                draw,
                recordsTotal = result.Total,
                recordsFiltered = result.Filtered,
                data = result.Rows.Select(x => new
                {
                    x.VoucherId, x.Number, date = x.Date.ToString("yyyy-MM-dd"),
                    x.PartyName, x.Status, x.Taxable, x.Cgst, x.Sgst, x.Igst, x.Total
                })
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.View)]
    public async Task<IActionResult> ReturnSources(string billType, int partyId, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            if (branchContext.BCode is null)
            {
                return BadRequest(new { message = "Select one branch before choosing an original bill." });
            }
            return Json(await _service.ReturnSourcesAsync(
                companyId, billType, partyId, branchContext.BCode));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.View)]
    public async Task<IActionResult> ReturnLines(
        string billType, int partyId, long originalVoucherId, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            if (branchContext.BCode is null)
            {
                return BadRequest(new { message = "Select one branch before choosing an original bill." });
            }
            return Json(await _service.ReturnLinesAsync(
                companyId, billType, partyId, originalVoucherId, branchContext.BCode));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(
        string billType = "SALE", string? menu = null, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (billType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN"))
        {
            return BadRequest();
        }

        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        ViewBag.BranchContext = branchContext;
        ViewBag.MenuAlias = menu;
        ViewBag.QuickAddCategories = await _itemService.CategoriesAsync(companyId);
        ViewBag.QuickAddUnits = await _unitService.GetAsync(companyId);
        ViewBag.QuickAddTaxOptions = await _itemService.TaxOptionsAsync(companyId);
        ViewBag.QuickAddStates = await _partyService.GetStatesAsync();
        var model = await CreateViewModelAsync(companyId, billType, branchContext.BCode);
        model.BCode = branchContext.BCode;
        return View(model);
    }

    [HttpPost]
    [RequireMenuAccess("bill", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BillCreateViewModel model, string? menu)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, model.BCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        if (branchContext.BCode is null)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = "Select one branch before posting a bill.",
                code = "BRANCH_REQUIRED"
            });
        }
        model.BCode = branchContext.BCode;

        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ModelState.Values.SelectMany(x => x.Errors)
                    .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the bill details.",
                fieldErrors = ModelState
                    .Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(
                        x => x.Key,
                        x => x.Value!.Errors.Select(error => error.ErrorMessage).First()),
                code = "VALIDATION_FAILED"
            });
        }

        try
        {
            var result = await _service.PostAsync(companyId, userId, new BillDraft(
                model.BillType, model.Date, model.PartyId, model.SubType,
                model.PaymentModeId, model.BankAccountId, model.VehicleId,
                model.ReferenceNo, model.ReferenceDate, model.Narration,
                ToDispatchDraft(model.Dispatch) with
                {
                    ShipToName = FirstNonBlank(model.Dispatch.ShipToName, model.ConsigneeName),
                    ShipToAddress = FirstNonBlank(model.Dispatch.ShipToAddress, model.ConsigneeAddress),
                    ShipToGstin = FirstNonBlank(model.Dispatch.ShipToGstin, model.ConsigneeGstin),
                    ShipToState = FirstNonBlank(model.Dispatch.ShipToState, model.ConsigneeState)
                },
                model.Lines.Select(x => new BillDraftLine(
                    x.ItemId, x.Quantity, x.SecondaryQuantity,
                    x.Rate, x.DiscountAmount, x.DiscountPercent, x.RateUnitId,
                    x.UnitQuantitiesJson, x.BrowserBaseQuantity)).ToArray(),
                model.PaymentSplits.Select(x => new BillPaymentSplitDraft(
                    x.PaymentModeId, x.BankAccountId, x.Amount, x.ReferenceNo)).ToArray(),
                model.OriginalVoucherId,
                branchContext.BCode,
                model.BrowserGrandTotal));
            return Json(new
            {
                success = true,
                data = new { result.VoucherId, result.Number },
                message = $"Bill posted successfully: {result.Number}.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ex.Message,
                fieldErrors = new Dictionary<string, string>(),
                code = "VALIDATION_FAILED"
            });
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "P0001")
        {
            // Business-rule messages raised by the posting procedures (stock, financial year, payment mode).
            _logger.LogWarning("Bill {BillType} rejected for company {CompanyId}: {Reason}", model.BillType, companyId, ex.MessageText);
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ex.MessageText,
                fieldErrors = new Dictionary<string, string>(),
                code = "VALIDATION_FAILED"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to post {BillType} for company {CompanyId}", model.BillType, companyId);
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = "The bill could not be posted. Check the details and try again.",
                code = "BILL_POST_FAILED"
            });
        }
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.Update)]
    public async Task<IActionResult> Dispatch(long id, string billType, string? menu = null)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        if (billType is not ("SALE" or "PURCHASE"))
        {
            return BadRequest();
        }

        var invoice = await _service.GetInvoiceAsync(companyId, id);
        if (invoice is null || invoice.BillType != billType)
        {
            return NotFound();
        }

        ViewBag.MenuAlias = menu;
        return View(new BillDispatchEntryViewModel
        {
            VoucherId = id,
            BillType = billType,
            VoucherNumber = invoice.VoucherNumber,
            Dispatch = ToDispatchViewModel(invoice)
        });
    }

    [HttpPost]
    [RequireMenuAccess("bill", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dispatch(
        BillDispatchEntryViewModel model, string? menu)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        if (model.BillType is not ("SALE" or "PURCHASE"))
        {
            return BadRequest();
        }
        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the e-Way Bill details.",
                code = "VALIDATION_FAILED"
            });
        }

        try
        {
            await _service.UpdateDispatchAsync(
                companyId, model.VoucherId, model.BillType,
                ToDispatchDraft(model.Dispatch));
            return Json(new
            {
                success = true,
                data = new
                {
                    redirectUrl = Url.Action(nameof(Print), new
                    {
                        id = model.VoucherId,
                        billType = model.BillType,
                        menu
                    })
                },
                message = "Invoice and e-Way Bill details saved.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ex.Message,
                code = "VALIDATION_FAILED"
            });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to update dispatch data for voucher {VoucherId} in company {CompanyId}",
                model.VoucherId, companyId);
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = "Invoice details could not be saved. Check the e-Way Bill number and try again.",
                code = "DISPATCH_UPDATE_FAILED"
            });
        }
    }

    [HttpGet]
    [RequireMenuAccess("bill", MenuAccessOperation.Export)]
    public async Task<IActionResult> Print(long id, string billType, string? menu = null)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        if (billType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN"))
        {
            return BadRequest();
        }

        var invoice = await _service.GetInvoiceAsync(companyId, id);
        if (invoice is null)
        {
            return NotFound();
        }
        if (invoice.BillType != billType)
        {
            return NotFound();
        }
        if (billType is "SALE" or "SALE_RETURN")
        {
            var qrPath = CompanyQrAsset.SafePath(
                companyId, await _companySetupService.GetCompanyQrPathAsync(companyId));
            invoice = invoice with { CompanyQrImage = await ReadCompanyQrAsync(companyId, qrPath) };
        }
        var pdf = _exportService.ToBillInvoice(invoice);
        return File(pdf, "application/pdf",
            $"bill-of-supply-{invoice.VoucherNumber.Replace('/', '-')}.pdf");
    }

    [HttpPost]
    [RequireMenuAccess("bill", MenuAccessOperation.Delete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, string billType, string? menu, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (billType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN"))
        {
            return BadRequest();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            await _voucherService.CancelAsync(
                companyId, userId, id, billType, "Cancelled from bill history",
                branchContext.BCode);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index), new
                    { billType, menu, bCode = branchContext.BCode }) },
                message = "Bill cancelled. Its voucher number and audit history are preserved.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "BILL_CANCEL_BLOCKED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to cancel bill {VoucherId} for company {CompanyId}", id, companyId);
            return Json(new { success = false, data = (object?)null, message = "The bill could not be cancelled.", code = "BILL_CANCEL_FAILED" });
        }
    }

    private async Task<BillCreateViewModel> CreateViewModelAsync(
        int companyId, string billType, string? bcode)
    {
        var parties = await _service.PartiesAsync(companyId, billType);
        var items = await _service.ItemsAsync(
            companyId, bcode, billType is "SALE_RETURN" or "PURCHASE_RETURN");
        var options = await _service.FormOptionsAsync(companyId, bcode);
        var gstConfiguration = await _gstConfigurationService.GetAsync(companyId);
        var companyQrPath = billType is "SALE" or "SALE_RETURN"
            ? CompanyQrAsset.SafePath(companyId, await _companySetupService.GetCompanyQrPathAsync(companyId))
            : null;
        return new BillCreateViewModel
        {
            BillType = billType,
            SubType = billType switch
            {
                "SALE_RETURN" => "CREDIT_NOTE",
                "PURCHASE_RETURN" => "DEBIT_NOTE",
                _ => gstConfiguration.RegistrationType == "REGULAR"
                    ? "TAX_INVOICE"
                    : "BILL_OF_SUPPLY"
            },
            Parties = parties,
            Items = items,
            PaymentModes = options.PaymentModes,
            Banks = options.Banks,
            Vehicles = options.Vehicles,
            CompanyStateCode = options.CompanyStateCode,
            CompanyGstin = options.CompanyGstin,
            CompanyAddress = options.CompanyAddress,
            CompanyQrPath = companyQrPath,
            Dispatch = new BillDispatchViewModel
            {
                SupplyType = billType is "SALE" or "SALE_RETURN" ? "Outward-Supply" : "Inward-Supply",
                EwayGeneratedByGstin = options.CompanyGstin,
                DispatchFromAddress = options.CompanyAddress
            }
        };
    }

    private async Task<byte[]?> ReadCompanyQrAsync(int companyId, string? path)
    {
        var filePath = CompanyQrAsset.PhysicalPath(_environment, companyId, path);
        if (filePath is null)
        {
            return null;
        }

        try
        {
            return await System.IO.File.ReadAllBytesAsync(filePath);
        }
        catch (FileNotFoundException exception)
        {
            _logger.LogWarning(exception, "Company QR file is missing at {Path}", filePath);
            return null;
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Unable to read company QR file at {Path}", filePath);
            return null;
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Permission denied reading company QR file at {Path}", filePath);
            return null;
        }
    }

    private static BillDispatchDraft ToDispatchDraft(BillDispatchViewModel model) => new(
        model.BuyersOrderNo, model.BuyersOrderDate,
        model.DeliveryNoteNo, model.DeliveryNoteDate,
        model.DispatchDocNo, model.DispatchedThrough,
        model.LrRrNo, model.LrRrDate, model.Destination, model.MotorVehicleNo,
        model.DispatchRemarks, model.BillDetailsText, model.EwayBillNo, model.EwayDocNo,
        model.EwayModeCode, model.EwayGeneratedAt, model.EwayGeneratedByGstin,
        model.ApproxDistanceKm, model.EwayValidUpto, model.SupplyType, model.TransactionType,
        model.DispatchFromAddress, model.ShipToName, model.ShipToAddress, model.ShipToGstin,
        model.ShipToPan, model.ShipToState, model.TransporterId, model.TransporterName,
        model.TransporterDocNo, model.TransporterDocDate, model.EwayVehicleNo, model.FromPlace, model.CewbNo);

    private static BillDispatchViewModel ToDispatchViewModel(BillInvoice invoice) => new()
    {
        BuyersOrderNo = invoice.BuyersOrderNo,
        BuyersOrderDate = invoice.BuyersOrderDate,
        DeliveryNoteNo = invoice.DeliveryNoteNo,
        DeliveryNoteDate = invoice.DeliveryNoteDate,
        DispatchDocNo = invoice.DispatchDocNo,
        DispatchedThrough = invoice.DispatchedThrough,
        LrRrNo = invoice.LrRrNo,
        LrRrDate = invoice.LrRrDate,
        Destination = invoice.Destination,
        MotorVehicleNo = invoice.MotorVehicleNo,
        DispatchRemarks = invoice.DispatchRemarks,
        BillDetailsText = invoice.BillDetailsText,
        EwayBillNo = invoice.EwayBillNo,
        EwayDocNo = invoice.EwayDocNo,
        EwayModeCode = invoice.EwayModeCode,
        EwayGeneratedAt = invoice.EwayGeneratedAt,
        EwayGeneratedByGstin = FirstNonBlank(invoice.EwayGeneratedByGstin, invoice.SellerGstin),
        ApproxDistanceKm = invoice.ApproxDistance,
        EwayValidUpto = invoice.EwayValidUpto,
        SupplyType = FirstNonBlank(
            invoice.SupplyType, invoice.BillType == "SALE" ? "Outward-Supply" : "Inward-Supply"),
        TransactionType = FirstNonBlank(invoice.TransactionType, "Regular")!,
        DispatchFromAddress = FirstNonBlank(invoice.DispatchFromAddress, invoice.SellerAddress),
        ShipToName = FirstNonBlank(invoice.ConsigneeName, invoice.PartyName),
        ShipToAddress = FirstNonBlank(invoice.ShipToAddress, invoice.ConsigneeAddress, invoice.PartyAddress),
        ShipToGstin = FirstNonBlank(invoice.ConsigneeGstin, invoice.PartyGstin),
        ShipToPan = FirstNonBlank(invoice.ConsigneePan, invoice.PartyPan),
        ShipToState = FirstNonBlank(invoice.ConsigneeState, invoice.PartyState),
        TransporterId = invoice.TransporterId,
        TransporterName = invoice.TransporterName,
        TransporterDocNo = invoice.TransporterDocNo,
        TransporterDocDate = invoice.TransporterDocDate,
        EwayVehicleNo = invoice.EwayVehicleNo,
        FromPlace = invoice.FromPlace,
        CewbNo = invoice.CewbNo
    };

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
