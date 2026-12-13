namespace DBLayer.Entities;

public sealed record MenuEntity(
    int MenuId,
    string Name,
    string? Endpoint,
    string? Icon,
    int? ManuCode,
    int MenuUpperCode,
    int DisplayOrder,
    bool IsAdvanced = false);
