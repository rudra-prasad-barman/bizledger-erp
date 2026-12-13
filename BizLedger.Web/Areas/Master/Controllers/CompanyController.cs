using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.AppModel;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using BizLedger.Web.Services;
namespace BizLedger.Web.Areas.Master.Controllers;

[Area("Master")]
[Authorize]
public sealed class CompanyController : Controller
{
    private const long MaxCompanyQrBytes = 2 * 1024 * 1024;
    private readonly ICompanySetupService _companySetupService;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<CompanyController> _logger;

    public CompanyController(
        ICompanySetupService companySetupService,
        IWebHostEnvironment environment,
        ILogger<CompanyController> logger)
    {
        _companySetupService = companySetupService;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("company", MenuAccessOperation.View)]
    public async Task<IActionResult> Setup(string? section)
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var profile = await _companySetupService.GetCompanyProfileAsync(companyId);
        if (profile is null)
        {
            return NotFound();
        }

        var model = new CompanySetupViewModel
        {
            CompanyName = profile.CompanyName,
            MailingName = profile.MailingName,
            ShortName = profile.ShortName,
            Address = profile.Address,
            Country = profile.Country,
            Pincode = profile.Pincode,
            TelephoneNo = profile.TelephoneNo,
            FaxNo = profile.FaxNo,
            Email = profile.Email,
            OwnerName = profile.OwnerName,
            MobileNumber = profile.MobileNumber,
            EstablishDate = profile.EstablishDate,
            BusinessType = profile.BusinessType,
            Gstin = profile.Gstin,
            Pan = profile.Pan,
            StateName = profile.StateName,
            StateCode = profile.StateCode,
            Cin = profile.Cin,
            Fssai = profile.Fssai,
            Website = profile.Website,
            Signatory = profile.Signatory,
            InvoiceFooter = profile.InvoiceFooter,
            CompanyQrPath = CompanyQrAsset.SafePath(
                companyId, await _companySetupService.GetCompanyQrPathAsync(companyId)),
            FinancialYearFrom = profile.FinancialYearFrom,
            BooksBeginningFrom = profile.BooksBeginningFrom,
            MaintainAccounts = profile.MaintainAccounts,
            MaintainInventory = profile.MaintainInventory,
            MaintainGodowns = profile.MaintainGodowns,
            ShopMode = profile.ShopMode,
            ShowSimpleMeanings = profile.ShowSimpleMeanings,
            FinancialYears = await GetFinancialYearModelsAsync(companyId)
        };
        ViewBag.FinancialYearOnly = string.Equals(section, "financial-year", StringComparison.OrdinalIgnoreCase);
        return View(model);
    }

    [HttpPost]
    [RequireMenuAccess("company", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(CompanySetupViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = string.Join(" ", ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage)),
                fieldErrors = ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .ToDictionary(
                        entry => entry.Key,
                        entry => entry.Value!.Errors.Select(error => error.ErrorMessage).First()),
                code = "VALIDATION_ERROR"
            });
        }

        try
        {
            await _companySetupService.UpdateCompanyProfileAsync(companyId, userId, new CompanyProfileInput(
                model.CompanyName, model.MailingName, model.ShortName, model.Address,
                model.Country, model.Pincode, model.TelephoneNo, model.FaxNo, model.Email, model.OwnerName,
                model.MobileNumber, model.EstablishDate, model.BusinessType, model.Gstin, model.Pan,
                model.StateName, model.StateCode, model.Website, model.Signatory, model.InvoiceFooter,
                model.Cin, model.Fssai, model.FinancialYearFrom, model.BooksBeginningFrom,
                model.MaintainAccounts, model.MaintainInventory, model.MaintainGodowns,
                model.ShopMode, model.ShowSimpleMeanings));
            return Success("Company details saved.");
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Company setup update rejected for company {CompanyId}", companyId);
            return Failure("The company details could not be saved. Check GSTIN, PAN, and other values.", "COMPANY_UPDATE_FAILED");
        }
    }

    [HttpPost]
    [RequireMenuAccess("company", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(3_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 3_000_000)]
    public async Task<IActionResult> UploadQr(IFormFile? companyQrFile)
    {
        if (!TryGetIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (companyQrFile is null)
        {
            return FailureField("Choose a company QR image.", "companyQrFile", "VALIDATION_FAILED");
        }

        string? newQrPath = null;
        try
        {
            var image = await UploadedImageValidator.ReadAsync(
                companyQrFile, MaxCompanyQrBytes, "Company QR code");
            if (image is null)
            {
                return FailureField("Choose a company QR image.", "companyQrFile", "VALIDATION_FAILED");
            }

            var oldQrPath = CompanyQrAsset.SafePath(
                companyId, await _companySetupService.GetCompanyQrPathAsync(companyId));
            newQrPath = await SaveCompanyQrAsync(companyId, ImageOptimizer.Optimize(image, ImageUse.QrCode));
            var persisted = false;
            try
            {
                await _companySetupService.UpdateCompanyQrPathAsync(companyId, userId, newQrPath);
                persisted = true;
            }
            finally
            {
                if (!persisted)
                {
                    DeleteCompanyQr(newQrPath, companyId);
                }
            }

            DeleteCompanyQr(oldQrPath, companyId);
            return Success("Company QR code saved.");
        }
        catch (InvalidDataException exception)
        {
            return FailureField(exception.Message, "companyQrFile", "VALIDATION_FAILED");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Company QR update rejected for company {CompanyId}", companyId);
            return FailureField(exception.MessageText, "companyQrFile", "COMPANY_QR_UPDATE_FAILED");
        }
        catch (NpgsqlException exception)
        {
            _logger.LogError(exception, "Unable to update company QR for company {CompanyId}", companyId);
            return FailureField("The company QR code could not be saved.", "companyQrFile", "COMPANY_QR_UPDATE_FAILED");
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "Unable to store company QR for company {CompanyId}", companyId);
            return FailureField("The company QR image could not be stored.", "companyQrFile", "COMPANY_QR_FILE_FAILED");
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogError(exception, "Permission denied storing company QR for company {CompanyId}", companyId);
            return FailureField("The server could not store the company QR image.", "companyQrFile", "COMPANY_QR_FILE_FAILED");
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [RequireMenuAccess("company", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveQr()
    {
        if (!TryGetIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        var oldQrPath = CompanyQrAsset.SafePath(
            companyId, await _companySetupService.GetCompanyQrPathAsync(companyId));
        try
        {
            await _companySetupService.UpdateCompanyQrPathAsync(companyId, userId, null);
            DeleteCompanyQr(oldQrPath, companyId);
            return Success("Company QR code removed.");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Company QR removal rejected for company {CompanyId}", companyId);
            return Failure(exception.MessageText, "COMPANY_QR_REMOVE_FAILED");
        }
        catch (NpgsqlException exception)
        {
            _logger.LogError(exception, "Unable to remove company QR for company {CompanyId}", companyId);
            return Failure("The company QR code could not be removed.", "COMPANY_QR_REMOVE_FAILED");
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [RequireMenuAccess("financial-year", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateFinancialYear(CreateFinancialYearViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = string.Join(" ", ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage)),
                code = "VALIDATION_ERROR"
            });
        }

        try
        {
            await _companySetupService.CreateFinancialYearAsync(
                companyId, userId, model.Label, model.StartDate!.Value, model.EndDate!.Value);
            return Success("Financial year created with voucher numbering series.");
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Financial year creation rejected for company {CompanyId}", companyId);
            return Failure("Could not create the financial year. Check that the label is unique and dates do not overlap an existing year.", "FINANCIAL_YEAR_CREATE_FAILED");
        }
    }

    private async Task<IReadOnlyList<FinancialYearViewModel>> GetFinancialYearModelsAsync(int companyId)
    {
        var years = await _companySetupService.GetFinancialYearsAsync(companyId);
        return years.Select(year => new FinancialYearViewModel
        {
            FinancialYearId = year.FinancialYearId,
            Label = year.Label,
            StartDate = year.StartDate,
            EndDate = year.EndDate,
            IsClosed = year.IsClosed
        }).ToArray();
    }

    private bool TryGetIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }

    private JsonResult Success(string message) => Json(new
    {
        success = true,
        data = new { redirectUrl = Url.Action(nameof(Setup)) },
        message,
        code = "OK"
    });

    private JsonResult FailureField(string message, string field, string code) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        fieldErrors = new Dictionary<string, string> { [field] = message },
        code
    });

    private async Task<string> SaveCompanyQrAsync(int companyId, UploadedImage image)
    {
        var directory = GetCompanyDirectory(companyId);
        Directory.CreateDirectory(directory);
        var fileName = $"company-qr-{Guid.NewGuid():N}{image.Extension}";
        var filePath = Path.Combine(directory, fileName);
        try
        {
            await using var output = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await output.WriteAsync(image.Content);
        }
        catch (IOException)
        {
            DeletePhysicalQrFile(filePath);
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            DeletePhysicalQrFile(filePath);
            throw;
        }

        return $"/client/{companyId}/{fileName}";
    }

    private string GetCompanyDirectory(int companyId)
    {
        var webRoot = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        return Path.Combine(webRoot, "client", companyId.ToString());
    }

    private void DeleteCompanyQr(string? oldQrPath, int companyId)
    {
        var safePath = CompanyQrAsset.SafePath(companyId, oldQrPath);
        if (safePath is null)
        {
            return;
        }

        var fileName = safePath[($"/client/{companyId}/").Length..];
        var filePath = Path.Combine(GetCompanyDirectory(companyId), fileName);
        DeletePhysicalQrFile(filePath);
    }

    private void DeletePhysicalQrFile(string filePath)
    {
        if (!System.IO.File.Exists(filePath))
        {
            return;
        }
        try
        {
            System.IO.File.Delete(filePath);
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Unable to remove replaced company QR {Path}", filePath);
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Permission denied removing company QR {Path}", filePath);
        }
    }

    private JsonResult Failure(string message, string code) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        code
    });
}
