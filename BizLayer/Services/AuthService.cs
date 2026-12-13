using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class AuthService : IAuthService
{
    private readonly AuthRepository _authRepository;
    private readonly BrandingRepository _brandingRepository;

    public AuthService(AuthRepository authRepository, BrandingRepository brandingRepository)
    {
        _authRepository = authRepository;
        _brandingRepository = brandingRepository;
    }

    public async Task<IReadOnlyList<LoginCompanyInfo>> GetActiveCompaniesAsync()
    {
        var companies = await _brandingRepository.GetActiveCompaniesAsync();
        return companies.Select(x => new LoginCompanyInfo(
            x.CompanyId, x.CompanyName,
            SafeAsset(x.LogoUrl, x.CompanyId, "/img/default-logo.png"),
            SafeAsset(x.LoginBackgroundUrl, x.CompanyId, "/img/default-login-bg.png"),
            Math.Clamp(x.LoginBackgroundOpacity, 0m, 1m))).ToArray();
    }

    public async Task<LoginResult?> AuthenticateAsync(string userName, string password, int companyId)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password) || companyId <= 0)
        {
            return null;
        }

        var result = await _authRepository.AuthenticateAsync(userName.Trim(), password, companyId);
        return result is null
            ? null
            : result with
            {
                LogoUrl = SafeAsset(result.LogoUrl, companyId, "/img/default-logo.png"),
                LoginBackgroundUrl = SafeAsset(result.LoginBackgroundUrl, companyId, "/img/default-login-bg.png"),
                LoginBackgroundOpacity = Math.Clamp(result.LoginBackgroundOpacity, 0m, 1m)
            };
    }

    private static string SafeAsset(string? path, int companyId, string fallback)
    {
        if (path is null)
        {
            return fallback;
        }

        var prefix = $"/client/{companyId}/";
        var fileName = path.StartsWith(prefix, StringComparison.Ordinal)
            ? path.Substring(prefix.Length)
            : "";
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var safeFileName = fileName.Length > 0 && fileName != "." && fileName != ".." &&
                           !fileName.Contains("..", StringComparison.Ordinal) &&
                           fileName.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.');
        return safeFileName && Path.GetFileName(fileName) == fileName &&
               (extension is ".png" or ".jpg" or ".jpeg")
            ? path
            : fallback;
    }
}
