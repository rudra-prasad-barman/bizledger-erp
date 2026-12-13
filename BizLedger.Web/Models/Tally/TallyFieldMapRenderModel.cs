using BizLayer.ViewModel.Tally;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BizLedger.Web.Models.Tally;

public sealed class TallyFieldMapRenderModel
{
    public IReadOnlyList<TallyFieldMapEntry> Fields { get; init; } = Array.Empty<TallyFieldMapEntry>();
    public IReadOnlyDictionary<int, object?> ValuesByOrder { get; init; } = new Dictionary<int, object?>();
    public IReadOnlyDictionary<int, string> InputNamesByOrder { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> IdsByOrder { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, IEnumerable<SelectListItem>> OptionsByOrder { get; init; } = new Dictionary<int, IEnumerable<SelectListItem>>();
    public IReadOnlyDictionary<int, string> ConditionControlKeysByOrder { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> ConditionSourceKeysByOrder { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> ConditionValuesByOrder { get; init; } = new Dictionary<int, string>();
    public string IdPrefix { get; init; } = "tallyField";
    public string? Id { get; init; }
    public string? CssClass { get; init; }
}
