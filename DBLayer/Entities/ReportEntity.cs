namespace DBLayer.Entities;

public sealed record ReportOption(int Id, string Name);

public sealed record ReportTable(
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<object?>> Rows);
