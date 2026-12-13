using System.Globalization;
using System.Security.Claims;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BizLedger.Web.Services;
using BizLedger.Web.ViewModels;

namespace BizLedger.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class PortfolioController : Controller
{
    private const long MaxImageBytes = 5 * 1024 * 1024;
    private readonly IPortfolioContentService _service;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<PortfolioController> _logger;

    public PortfolioController(
        IPortfolioContentService service,
        IWebHostEnvironment environment,
        ILogger<PortfolioController> logger)
    {
        _service = service;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet("/Admin/Portfolio/Index")]
    [RequireMenuAccess("portfolio", MenuAccessOperation.View)]
    public async Task<IActionResult> Index([FromServices] DBLayer.Repositories.PortfolioMessageRepository messages)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        ViewData["UnreadMessages"] = await messages.CountUnreadAsync(companyId);
        var model = PortfolioSettingsViewModel.From(await _service.GetAsync(companyId));
        model.LogoUrl = User.FindFirstValue("logo") ?? model.LogoUrl;
        return View("~/Areas/Admin/Views/Portfolio/Index.cshtml", model);
    }

    [HttpPost("/Admin/Portfolio/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("portfolio", MenuAccessOperation.Update)]
    [RequestSizeLimit(32_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 32_000_000)]
    public async Task<IActionResult> Save(PortfolioSettingsViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        model.Fleet ??= new();
        model.Feeds ??= new();
        if (model.Fleet.Count is < 1 or > BizLayer.AppModel.PortfolioContentInfo.MaxVehicles)
        {
            ModelState.AddModelError(nameof(model.Fleet),
                $"Add between 1 and {BizLayer.AppModel.PortfolioContentInfo.MaxVehicles} vehicles.");
            return ValidationFailure();
        }

        if (model.Feeds.Count > BizLayer.AppModel.PortfolioContentInfo.MaxFeeds)
        {
            ModelState.AddModelError(nameof(model.Feeds),
                $"Add at most {BizLayer.AppModel.PortfolioContentInfo.MaxFeeds} fish-feed cards.");
            return ValidationFailure();
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var imageField = "Fleet[0].ImageFile";
        var createdFiles = new List<string>();
        try
        {
            var current = await _service.GetAsync(companyId);
            var content = model.ToContent(current);
            // Field is the form field name, so an error is shown under the right file box.
            var uploads = new List<(IFormFile? File, Action<string> SetUrl, string Prefix, string Description, string Field)>();
            for (var index = 0; index < model.Fleet.Count; index++)
            {
                var vehicle = content.Fleet[index];
                var number = index + 1;
                uploads.Add((model.Fleet[index].ImageFile, url => vehicle.Image = url,
                    $"car-{number}-main", $"Vehicle {number} main photo", $"Fleet[{index}].ImageFile"));
                uploads.Add((model.Fleet[index].SideImage1File, url => vehicle.SideImages[0] = url,
                    $"car-{number}-side-1", $"Vehicle {number} side photo 1", $"Fleet[{index}].SideImage1File"));
                uploads.Add((model.Fleet[index].SideImage2File, url => vehicle.SideImages[1] = url,
                    $"car-{number}-side-2", $"Vehicle {number} side photo 2", $"Fleet[{index}].SideImage2File"));
            }

            for (var index = 0; index < model.Feeds.Count; index++)
            {
                var feed = content.Feeds[index];
                uploads.Add((model.Feeds[index].ImageFile, url => feed.Image = url,
                    $"feed-{index + 1}", $"Fish-feed card {index + 1} photo", $"Feeds[{index}].ImageFile"));
            }

            var validatedUploads = new List<(UploadedImage Image, Action<string> SetUrl, string Prefix)>();
            foreach (var upload in uploads)
            {
                imageField = upload.Field;
                var image = await UploadedImageValidator.ReadAsync(upload.File, MaxImageBytes, upload.Description);
                if (image is not null)
                {
                    validatedUploads.Add((ImageOptimizer.Optimize(image, ImageUse.Photo), upload.SetUrl, upload.Prefix));
                }
            }

            try
            {
                foreach (var upload in validatedUploads)
                {
                    var url = await SaveImageAsync(companyId, upload.Prefix, upload.Image, createdFiles);
                    upload.SetUrl(url);
                }

                await _service.SaveAsync(companyId, userId, content);
                PublicPortfolioCache.Clear(HttpContext);
            }
            catch
            {
                DeleteCreatedFiles(createdFiles);
                throw;
            }

            DeleteReplacedAssets(companyId, current, content);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "Portfolio settings saved.",
                code = "OK"
            });
        }
        catch (InvalidDataException exception)
        {
            return Failure(exception.Message, "VALIDATION_FAILED", imageField);
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            _logger.LogWarning(exception, "Portfolio save failed for company {CompanyId}", companyId);
            return NotFound(new { success = false, message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to save portfolio settings for company {CompanyId}", companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = "Portfolio settings could not be saved." });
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

        return $"/client/{companyId.ToString(CultureInfo.InvariantCulture)}/portfolio/{fileName}";
    }

    private string GetCompanyDirectory(int companyId)
    {
        var webRoot = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        return Path.Combine(webRoot, "client", companyId.ToString(CultureInfo.InvariantCulture), "portfolio");
    }

    private void DeleteCreatedFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            DeleteFile(path, "incomplete portfolio upload");
        }
    }

    private void DeleteReplacedAssets(int companyId, BizLayer.AppModel.PortfolioContentInfo previous,
        BizLayer.AppModel.PortfolioContentInfo updated)
    {
        var retained = GetImagePaths(updated).ToHashSet(StringComparer.Ordinal);
        var prefix = $"/client/{companyId}/portfolio/";
        foreach (var oldUrl in GetImagePaths(previous).Distinct(StringComparer.Ordinal))
        {
            if (retained.Contains(oldUrl) || !oldUrl.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var fileName = oldUrl[prefix.Length..];
            if (Path.GetFileName(fileName) != fileName)
            {
                continue;
            }

            DeleteFile(Path.Combine(GetCompanyDirectory(companyId), fileName), "replaced portfolio image");
        }
    }

    private static IEnumerable<string> GetImagePaths(BizLayer.AppModel.PortfolioContentInfo content) =>
        new[] { content.Hero.VehicleImage, content.Hero.FeedImage }
            .Concat(content.Fleet.Select(vehicle => vehicle.Image))
            .Concat(content.Fleet.SelectMany(vehicle => vehicle.SideImages))
            .Concat(content.Feeds.Select(feed => feed.Image))
            .Where(path => !string.IsNullOrEmpty(path));

    private void DeleteFile(string path, string description)
    {
        if (!System.IO.File.Exists(path))
        {
            return;
        }

        try
        {
            System.IO.File.Delete(path);
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Unable to remove {Description} {Path}", description, path);
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Permission denied removing {Description} {Path}", description, path);
        }
    }

    private IActionResult ValidationFailure() => BadRequest(new
    {
        success = false,
        message = ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the portfolio settings."
    });

    private IActionResult Failure(string message, string code = "VALIDATION_FAILED", string? fieldName = null) =>
        BadRequest(new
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
}
