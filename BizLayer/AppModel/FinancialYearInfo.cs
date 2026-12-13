namespace BizLayer.AppModel;

public sealed record FinancialYearInfo(
    int FinancialYearId,
    string Label,
    DateTime StartDate,
    DateTime EndDate,
    bool IsClosed,
    bool IsCurrent = false);
