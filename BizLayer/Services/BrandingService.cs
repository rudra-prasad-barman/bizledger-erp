using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class BrandingService : IBrandingService
{
    private readonly BrandingRepository _repository;

    public BrandingService(BrandingRepository repository)
    {
        _repository = repository;
    }

    public async Task<BrandingInfo?> GetAsync(int companyId)
    {
        var branding = await _repository.GetAsync(companyId);
        return branding is null
            ? null
            : new BrandingInfo(
                SafeStoredPath(companyId, branding.LogoUrl),
                SafeStoredPath(companyId, branding.LoginBackgroundUrl),
                Math.Clamp(branding.LoginBackgroundOpacity, 0m, 1m));
    }

    public Task UpdateAsync(
        int companyId, int userId, string? logoUrl, string? backgroundUrl, decimal opacity)
    {
        if (opacity is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(opacity), "Overlay opacity must be between 0 and 1.");
        }

        ValidatePath(companyId, logoUrl);
        ValidatePath(companyId, backgroundUrl);
        return _repository.UpdateAsync(companyId, userId, logoUrl, backgroundUrl, opacity);
    }

    private static void ValidatePath(int companyId, string? path)
    {
        if (path is null)
        {
            return;
        }

        if (SafeStoredPath(companyId, path) is null)
        {
            throw new ArgumentException("Branding files must use a relative path inside this company's branding folder.");
        }
    }

    private static string? SafeStoredPath(int companyId, string? path)
    {
        if (path is null)
        {
            return null;
        }

        var expectedPrefix = $"/client/{companyId}/";
        var fileName = path.StartsWith(expectedPrefix, StringComparison.Ordinal)
            ? path.Substring(expectedPrefix.Length)
            : "";
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var safeFileName = fileName.Length > 0 && fileName != "." && fileName != ".." &&
                           !fileName.Contains("..", StringComparison.Ordinal) &&
                           fileName.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.');
        return safeFileName && Path.GetFileName(fileName) == fileName &&
               (extension is ".png" or ".jpg" or ".jpeg")
            ? path
            : null;
    }
}
