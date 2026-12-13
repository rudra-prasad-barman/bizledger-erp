using BizLayer.AppModel;

namespace BizLedger.Web.Areas.Reports.Models;

public sealed class GstReportPageViewModel(string reportType, DateTime from, DateTime to)
{
    public string ReportType { get; } = reportType;
    public DateTime From { get; } = from;
    public DateTime To { get; } = to;
    public Gstr1ReportInfo? Gstr1 { get; set; }
    public Gstr2ReportInfo? Gstr2 { get; set; }
    public Gstr3BReportInfo? Gstr3B { get; set; }

    public string Title => ReportType switch
    {
        "GSTR1" => "GSTR-1 Report",
        "GSTR2" => "GSTR-2 Purchase GST",
        "GSTR3B" => "GSTR-3B Summary",
        _ => "GST Report"
    };
}
