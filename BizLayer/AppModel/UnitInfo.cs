namespace BizLayer.AppModel;

public sealed record UnitInfo(
    int UnitId,
    string Name,
    string Symbol,
    string? UqcCode,
    short DecimalPlaces,
    bool IsActive);
