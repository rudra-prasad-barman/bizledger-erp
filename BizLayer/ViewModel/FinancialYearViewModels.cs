using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class FinancialYearPageViewModel
{
    public IReadOnlyList<FinancialYearInfo> FinancialYears { get; set; }
        = Array.Empty<FinancialYearInfo>();
}

public sealed class FinancialYearStateViewModel
{
    [Range(1, int.MaxValue)]
    public int FinancialYearId { get; set; }

    public bool IsCurrent { get; set; }
    public bool IsClosed { get; set; }
}
