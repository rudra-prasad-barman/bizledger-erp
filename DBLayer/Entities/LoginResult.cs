namespace DBLayer.Entities;

public sealed record LoginResult(
    int UserId,
    int CompanyId,
    string UserName,
    string FullName,
    string CompanyName,
    string? LogoUrl,
    string? LoginBackgroundUrl,
    decimal LoginBackgroundOpacity,
    string Role);
