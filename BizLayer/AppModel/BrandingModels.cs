namespace BizLayer.AppModel;

public sealed record BrandingInfo(
    string? LogoUrl,
    string? LoginBackgroundUrl,
    decimal LoginBackgroundOpacity);

public sealed record LoginCompanyInfo(
    int CompanyId,
    string CompanyName,
    string LogoUrl,
    string LoginBackgroundUrl,
    decimal LoginBackgroundOpacity);
