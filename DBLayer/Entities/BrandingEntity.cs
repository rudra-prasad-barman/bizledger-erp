namespace DBLayer.Entities;

public sealed record BrandingProfile(
    string? LogoUrl,
    string? LoginBackgroundUrl,
    decimal LoginBackgroundOpacity);

public sealed record LoginCompany(
    int CompanyId,
    string CompanyName,
    string? LogoUrl,
    string? LoginBackgroundUrl,
    decimal LoginBackgroundOpacity);
