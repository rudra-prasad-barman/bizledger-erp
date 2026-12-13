namespace BizLayer.AppModel;

public sealed record ReportOption(int Id, string Name);

public sealed record ReportTable(
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<object?>> Rows);

public static class ReportDisplay
{
    private static readonly System.Globalization.CultureInfo NumberCulture =
        System.Globalization.CultureInfo.GetCultureInfo("en-IN");

    public static string Format(object? value) => value switch
    {
        null => "",
        DateTime date => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        decimal number => number.ToString("N2", NumberCulture),
        bool boolean => boolean ? "Yes" : "No",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? ""
    };
}

public sealed record ReportPage(
    IReadOnlyList<ReportOption> Ledgers,
    IReadOnlyList<ReportOption> Items,
    IReadOnlyList<ReportOption> BankAccounts,
    ReportTable? Result);
