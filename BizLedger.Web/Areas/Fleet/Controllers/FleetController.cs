using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Fleet.Controllers;

[Area("Fleet")]
[Authorize]
public sealed class FleetController : Controller
{
    private readonly IFleetService _service;
    private readonly ILogger<FleetController> _logger;
    private readonly IBranchContextService _branchContextService;

    public FleetController(
        IFleetService service, ILogger<FleetController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public IActionResult Index(string? menu = null)
    {
        ViewBag.MenuAlias = menu;
        return View();
    }

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> VehicleData(int draw, int start, int length, string? menu = null)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var result = await _service.SearchVehiclesAsync(
            companyId, Request.Form["search[value]"].FirstOrDefault(), start, length,
            string.Equals(menu, "CAR COMPLIANCE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(menu, "VEHICLE COMPLIANCE", StringComparison.OrdinalIgnoreCase));
        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data = result.Rows.Select(x => new
            {
                x.Id, x.Number, x.Model, x.Owner, x.InsuranceExpiry,
                x.PermitExpiry, x.FitnessExpiry, x.PucExpiry, x.IsActive
            })
        });
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> Vehicle(int? id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var vehicle = id.HasValue ? await _service.GetVehicleAsync(companyId, id.Value) : null;
        if (id.HasValue && vehicle is null)
        {
            return NotFound();
        }

        return View(vehicle is null ? new VehicleViewModel() : new VehicleViewModel
        {
            Id = vehicle.Id,
            Number = vehicle.Number,
            VehicleModel = vehicle.Model,
            Owner = vehicle.Owner,
            InsuranceExpiry = vehicle.InsuranceExpiry,
            PermitExpiry = vehicle.PermitExpiry,
            FitnessExpiry = vehicle.FitnessExpiry,
            PucExpiry = vehicle.PucExpiry,
            IsActive = vehicle.IsActive
        });
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> VehicleDetails(int id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var vehicle = await _service.GetVehicleAsync(companyId, id);
        return vehicle is null ? NotFound() : View(vehicle);
    }

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.Delete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVehicle(int id)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        var vehicle = await _service.GetVehicleAsync(companyId, id);
        if (vehicle is null)
        {
            return NotFound();
        }

        if (!vehicle.IsActive)
        {
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "Vehicle is already inactive.",
                code = "OK"
            });
        }

        try
        {
            await _service.SaveVehicleAsync(companyId, userId, vehicle with { IsActive = false });
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "Vehicle marked inactive. Trip and expense history is preserved.",
                code = "OK"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to deactivate vehicle {VehicleId} for company {CompanyId}", id, companyId);
            return Json(new { success = false, data = (object?)null, message = DbErrorMessage.For(ex, "The vehicle could not be deactivated."), code = "VEHICLE_DELETE_FAILED" });
        }
    }

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.AddOrUpdate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVehicle(VehicleViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        try
        {
            var id = await _service.SaveVehicleAsync(companyId, userId, new VehicleInfo(
                model.Id, model.Number, model.VehicleModel, model.Owner, model.InsuranceExpiry,
                model.PermitExpiry, model.FitnessExpiry, model.PucExpiry, model.IsActive));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = $"Vehicle saved (ID {id}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "VALIDATION_FAILED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to save vehicle for company {CompanyId}", companyId);
            return Json(new { success = false, data = (object?)null, message = DbErrorMessage.For(ex, "The vehicle could not be saved."), code = "VEHICLE_SAVE_FAILED" });
        }
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public IActionResult Trips() => View();

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> TripData(int draw, int start, int length)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var result = await _service.SearchTripsAsync(
            companyId, Request.Form["search[value]"].FirstOrDefault(), start, length);
        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data = result.Rows.Select(x => new
            {
                x.Date, x.VehicleNumber, x.From, x.To, x.Customer, x.VoucherNumber, x.Amount,
                x.DriverName, x.DriverPayAmount, x.DriverPayStatus, x.PaidAmount, x.BalanceDue, x.PaymentStatus
            })
        });
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.Add)]
    public async Task<IActionResult> CreateTrip()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(new FleetTripViewModel { Options = await _service.OptionsAsync(companyId) });
    }

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTrip(FleetTripViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        try
        {
            var voucherId = await _service.PostTripAsync(companyId, userId, new FleetTripDraft(
                model.Date, model.VehicleId, model.Amount, model.CustomerId,
                model.SettlementLedgerId, model.From, model.To, model.Remarks,
                model.DriverName, model.DriverMobile, model.DriverPayAmount, model.DriverPayStatus,
                model.PaymentSplits.Select(split => new FleetPaymentSplitDraft(
                    split.PaymentModeId, split.BankAccountId, split.Amount, split.ReferenceNo)).ToArray()));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Trips)) },
                message = $"Trip posted (voucher #{voucherId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "VALIDATION_FAILED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to post vehicle trip for company {CompanyId}", companyId);
            return Json(new { success = false, data = (object?)null, message = DbErrorMessage.For(ex, "The trip could not be posted."), code = "TRIP_POST_FAILED" });
        }
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public IActionResult Expenses() => View();

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> ExpenseData(int draw, int start, int length)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var result = await _service.SearchExpensesAsync(
            companyId, Request.Form["search[value]"].FirstOrDefault(), start, length);
        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data = result.Rows.Select(x => new
            {
                x.Date, x.VehicleNumber, x.ExpenseType, x.VoucherNumber, x.Amount, x.Remarks,
                x.PaymentModeId, x.BankAccountId, x.DriverName, x.ReferenceNo
            })
        });
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.Add)]
    public async Task<IActionResult> CreateExpense()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(new FleetExpenseViewModel { Options = await _service.OptionsAsync(companyId) });
    }

    [HttpPost]
    [RequireMenuAccess("fleet", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateExpense(FleetExpenseViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        try
        {
            var voucherId = await _service.PostExpenseAsync(companyId, userId, new FleetExpenseDraft(
                model.Date, model.VehicleId, model.ExpenseType, model.Amount,
                model.PaymentLedgerId, model.Remarks, model.PaymentModeId,
                model.BankAccountId, model.DriverName, model.ReferenceNo));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Expenses)) },
                message = $"Expense posted (voucher #{voucherId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "VALIDATION_FAILED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to post vehicle expense for company {CompanyId}", companyId);
            return Json(new { success = false, data = (object?)null, message = DbErrorMessage.For(ex, "The expense could not be posted."), code = "EXPENSE_POST_FAILED" });
        }
    }

    [HttpGet]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> Profitability(
        int? vehicleId, DateTime? from, DateTime? to, string? menu = null, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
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
        var options = await _service.OptionsAsync(companyId);
        var fromDate = from?.Date ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var toDate = to?.Date ?? DateTime.Today;
        var model = new FleetProfitabilityViewModel
        {
            VehicleId = vehicleId ?? 0,
            From = fromDate,
            To = toDate,
            Vehicles = options.Vehicles
        };
        ViewBag.MenuAlias = menu;
        if (vehicleId.HasValue)
        {
            try
            {
                model.Result = await _service.ProfitabilityAsync(
                    companyId, vehicleId.Value, fromDate, toDate, branchContext.BCode);
                if (model.Result is null)
                {
                    return NotFound();
                }
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                ViewBag.Error = ex.Message;
            }
        }

        return View(model);
    }

    [HttpGet("/Fleet/Fleet/Compliance")]
    [RequireMenuAccess("fleet", MenuAccessOperation.View)]
    public async Task<IActionResult> Compliance()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        ViewBag.MenuAlias = "CAR COMPLIANCE";
        return View("Index");
    }

    private JsonResult ValidationFailure() => Json(new
    {
        success = false,
        data = (object?)null,
        message = ModelState.Values.SelectMany(x => x.Errors)
            .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the submitted details.",
        code = "VALIDATION_FAILED"
    });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
