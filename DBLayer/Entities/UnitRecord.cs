namespace DBLayer.Entities;

public sealed record UnitRecord(
    int UnitId,
    string Name,
    string Symbol,
    string? UqcCode,
    short DecimalPlaces,
    bool IsActive);
