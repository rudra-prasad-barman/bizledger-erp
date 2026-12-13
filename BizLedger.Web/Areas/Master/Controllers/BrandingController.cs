using System.Globalization;
using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BizLedger.Web.Services;

namespace BizLedger.Web.Areas.Master.Controllers;

[Area("Master")]
[Authorize]
public sealed class BrandingController : Controller
{
    private const long MaxImageBytes = 2 * 1024 * 1024;
    private readonly IBrandingService _service;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<BrandingController> _logger;

    public BrandingController(
        IBrandingService service,
        IWebHostEnvironment environment,
        ILogger<BrandingController> logger)
    {
        _service = service;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("branding", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var branding = await _service.GetAsync(companyId);
        if (branding is null)
        {
            return NotFound();
        }

        return View(new BrandingViewModel
        {
            LogoUrl = branding.LogoUrl ?? "/img/default-logo.png",
            BackgroundUrl = branding.LoginBackgroundUrl ?? "/img/default-login-bg.png",
            OverlayOpacity = branding.LoginBackgroundOpacity
        });
    }

    [HttpPost]
    [RequireMenuAccess("branding", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(5_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_000_000)]
    public async Task<IActionResult> Update(
        BrandingViewModel model, IFormFile? logoFile, IFormFile? backgroundFile)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (logoFile is not null && model.ResetLogo)
        {
            return Failure("Choose either a new login image or reset it, not both.", "VALIDATION_FAILED", "logoFile");
        }

        if (backgroundFile is not null && model.ResetBackground)
        {
            return Failure("Choose either a new background or reset it, not both.", "VALIDATION_FAILED", "backgroundFile");
        }

        if (!ModelState.IsValid)
        {
            return Failure(ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the branding settings.");
        }

        var current = await _service.GetAsync(companyId);
        if (current is null)
        {
            return NotFound();
        }

        var imageField = "logoFile";
        try
        {
            var logo = await ReadImageAsync(logoFile, "Login page image", ImageUse.Logo);
            imageField = "backgroundFile";
            var background = await ReadImageAsync(backgroundFile, "Login background image", ImageUse.Background);
            var createdFiles = new List<string>();
            var logoUrl = model.ResetLogo ? null : current.LogoUrl;
            var backgroundUrl = model.ResetBackground ? null : current.LoginBackgroundUrl;

            try
            {
                if (logo is not null)
                {
                    logoUrl = await SaveImageAsync(companyId, "logo", logo, createdFiles);
                }

                if (background is not null)
                {
                    backgroundUrl = await SaveImageAsync(companyId, "background", background, createdFiles);
                }

                await _service.UpdateAsync(
                    companyId, userId, logoUrl, backgroundUrl, model.OverlayOpacity);
                PublicPortfolioCache.Clear(HttpContext);
            }
            catch
            {
                DeleteCreatedFiles(createdFiles);
                throw;
            }

            DeleteOldAsset(companyId, current.LogoUrl, logoUrl, "logo-");
            DeleteOldAsset(companyId, current.LoginBackgroundUrl, backgroundUrl, "background-");
            if (logoFile is not null || model.ResetLogo)
            {
                await RefreshLogoClaimAsync(logoUrl ?? "/img/default-logo.png");
            }

            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "Branding settings saved.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (InvalidDataException ex)
        {
            return Failure(ex.Message, "VALIDATION_FAILED", imageField);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to update branding for company {CompanyId}", companyId);
            return Failure("Branding could not be saved. Check the server logs and try again.", "BRANDING_SAVE_FAILED");
        }
    }

    private async Task<string> SaveImageAsync(
        int companyId, string prefix, UploadedImage image, ICollection<string> createdFiles)
    {
        var directory = GetCompanyDirectory(companyId);
        Directory.CreateDirectory(directory);
        var fileName = $"{prefix}-{Guid.NewGuid():N}{image.Extension}";
        var path = Path.Combine(directory, fileName);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            createdFiles.Add(path);
            await output.WriteAsync(image.Content);
        }

        return $"/client/{companyId.ToString(CultureInfo.InvariantCulture)}/{fileName}";
    }

    private string GetCompanyDirectory(int companyId)
    {
        var webRoot = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        return Path.Combine(webRoot, "client", companyId.ToString(CultureInfo.InvariantCulture));
    }

    private void DeleteCreatedFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (System.IO.File.Exists(path))
            {
                try
                {
                    System.IO.File.Delete(path);
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "Unable to remove incomplete branding file {Path}", path);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger.LogWarning(ex, "Permission denied removing incomplete branding file {Path}", path);
                }
            }
        }
    }

    private void DeleteOldAsset(int companyId, string? oldUrl, string? newUrl, string expectedPrefix)
    {
        if (string.IsNullOrWhiteSpace(oldUrl) || string.Equals(oldUrl, newUrl, StringComparison.Ordinal))
        {
            return;
        }

        var relativePrefix = $"/client/{companyId}/";
        var fileName = oldUrl.StartsWith(relativePrefix, StringComparison.Ordinal)
            ? oldUrl.Substring(relativePrefix.Length)
            : "";
        if (string.IsNullOrWhiteSpace(fileName) ||
            !fileName.StartsWith(expectedPrefix, StringComparison.Ordinal) ||
            Path.GetFileName(fileName) != fileName)
        {
            return;
        }

        var path = Path.Combine(GetCompanyDirectory(companyId), fileName);
        if (System.IO.File.Exists(path))
        {
            try
            {
                System.IO.File.Delete(path);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Unable to remove replaced branding asset {Path}", path);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Permission denied removing replaced branding asset {Path}", path);
            }
        }
    }

    private async Task RefreshLogoClaimAsync(string logoUrl)
    {
        try
        {
            var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var identity = new ClaimsIdentity(User.Identity);
            var oldClaim = identity.FindFirst("logo");
            if (oldClaim is not null)
            {
                identity.RemoveClaim(oldClaim);
            }

            identity.AddClaim(new Claim("logo", logoUrl));
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                auth.Properties ?? new AuthenticationProperties());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Branding saved but the current session logo could not be refreshed.");
        }
    }

    private JsonResult Failure(
        string message, string code = "VALIDATION_FAILED", string? fieldName = null) =>
        Json(new
        {
            success = false,
            data = (object?)null,
            message,
            fieldErrors = fieldName is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { [fieldName] = message },
            code
        });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }

    private static async Task<UploadedImage?> ReadImageAsync(IFormFile? file, string description, ImageUse use)
    {
        var image = await UploadedImageValidator.ReadAsync(file, MaxImageBytes, description);
        return image is null ? null : ImageOptimizer.Optimize(image, use);
    }
}
