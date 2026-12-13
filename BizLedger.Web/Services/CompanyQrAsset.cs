using Microsoft.AspNetCore.Hosting;

namespace BizLedger.Web.Services;

public static class CompanyQrAsset
{
    public static string? SafePath(int companyId, string? path)
    {
        var prefix = $"/client/{companyId}/";
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var fileName = path[prefix.Length..];
        return fileName.StartsWith("company-qr-", StringComparison.Ordinal) &&
               Path.GetFileName(fileName) == fileName
            ? path
            : null;
    }

    public static string? PhysicalPath(IWebHostEnvironment environment, int companyId, string? path)
    {
        var safePath = SafePath(companyId, path);
        if (safePath is null)
        {
            return null;
        }

        var webRoot = environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(environment.ContentRootPath, "wwwroot");
        }

        var fileName = safePath[($"/client/{companyId}/").Length..];
        return Path.Combine(webRoot, "client", companyId.ToString(), fileName);
    }
}
