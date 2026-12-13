using BizLayer.Glossary;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BizLedger.Web.Helpers;

[HtmlTargetElement("term")]
public sealed class TermTagHelper : TagHelper
{
    private readonly TermGlossary _glossary;

    public TermTagHelper(TermGlossary glossary)
    {
        _glossary = glossary;
    }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        // Child content arrives HTML-encoded ("Profit &amp; Loss"); decode it so it is neither encoded
        // twice on output nor missed by the glossary lookup.
        var term = System.Net.WebUtility.HtmlDecode((await output.GetChildContentAsync()).GetContent()).Trim();
        var text = term;
        if (_glossary.TryGet(term, out var meaning))
        {
            output.Content.SetHtmlContent(
                $"{System.Net.WebUtility.HtmlEncode(term)} " +
                $"<span class=\"term-hint\">({System.Net.WebUtility.HtmlEncode(meaning)})</span>");
            return;
        }
        output.Content.SetContent(text);
    }
}
