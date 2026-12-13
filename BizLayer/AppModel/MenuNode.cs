namespace BizLayer.AppModel;

public sealed record MenuNode(
    int MenuId,
    string Name,
    string? Endpoint,
    string? Icon,
    IReadOnlyList<MenuNode> Children,
    string? Label = null)
{
    /// <summary>Text shown in the sidebar (Name stays the real tbl_manu name for permission lookups).</summary>
    public string DisplayName => Label ?? Name;
}
