using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BizLedger.Web.Helpers;

public static class HtmlHelpers
{
    public static HtmlString ErpText(this IHtmlHelper html, string name, string? label = null, string? value = null,
        bool required = false)
    {
        var requiredAttribute = required ? " required" : "";
        return new HtmlString($"""
            <div class="form-group row erp-field">
              {(string.IsNullOrWhiteSpace(label) ? "" : $"<label class=\"col-form-label col-md-4\" for=\"{name}\">{html.Encode(label)}</label>")}
              <div class="col-md-8">
                <input class="form-control erp-input" id="{name}" name="{name}" value="{html.Encode(value ?? "")}"{requiredAttribute} />
                <span class="invalid-feedback" data-valmsg-for="{name}"></span>
              </div>
            </div>
            """);
    }

    public static HtmlString ErpMoney(this IHtmlHelper html, string name, decimal value = 0, bool required = false)
        => ErpNumber(html, name, "Money", value.ToString("0.00"), required);

    public static HtmlString ErpQty(this IHtmlHelper html, string name, decimal value = 0, bool required = false)
        => ErpNumber(html, name, "Quantity", value.ToString("0.000"), required);

    public static HtmlString ErpDate(this IHtmlHelper html, string name, DateTime? value = null, bool required = false)
    {
        var dateValue = (value ?? DateTime.Today).ToString("yyyy-MM-dd");
        return new HtmlString($"<input class=\"form-control erp-input\" type=\"date\" id=\"{name}\" name=\"{name}\" value=\"{dateValue}\"{(required ? " required" : "")} /><span class=\"invalid-feedback\" data-valmsg-for=\"{name}\"></span>");
    }

    public static HtmlString ErpSelect(this IHtmlHelper html, string name, IEnumerable<SelectListItem> items,
        string? label = null, bool required = false)
    {
        var options = string.Join("", items.Select(item =>
            $"<option value=\"{html.Encode(item.Value)}\"{(item.Selected ? " selected" : "")}>{html.Encode(item.Text)}</option>"));
        return new HtmlString($"<div class=\"erp-field\"><label for=\"{name}\">{html.Encode(label ?? name)}</label><select class=\"erp-input\" id=\"{name}\" name=\"{name}\"{(required ? " required" : "")}>{options}</select></div>");
    }

    public static HtmlString ErpButton(this IHtmlHelper html, string text, string type = "submit",
        string cssClass = "btn btn-primary")
    {
        return new HtmlString($"<button type=\"{html.Encode(type)}\" class=\"{html.Encode(cssClass)}\">{html.Encode(text)}</button>");
    }

    private static HtmlString ErpNumber(IHtmlHelper html, string name, string label, string value, bool required)
    {
        return new HtmlString($"<div class=\"erp-field\"><label for=\"{name}\">{label}</label><input class=\"erp-input\" type=\"number\" step=\"{(label == "Quantity" ? "0.001" : "0.01")}\" id=\"{name}\" name=\"{name}\" value=\"{html.Encode(value)}\"{(required ? " required" : "")} /></div>");
    }
}
