namespace DBLayer.Entities;

public sealed record FinancialYearRecord(
    int FinancialYearId,
    string Label,
    DateTime StartDate,
    DateTime EndDate,
    bool IsClosed,
    bool IsCurrent = false);
