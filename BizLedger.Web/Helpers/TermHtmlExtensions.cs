using BizLayer.Glossary;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BizLedger.Web.Helpers;

public static class TermHtmlExtensions
{
    public static IHtmlContent Term(
        this IHtmlHelper html,
        TermGlossary glossary,
        string term)
    {
        if (!glossary.TryGet(term, out var meaning))
        {
            return html.Raw(System.Net.WebUtility.HtmlEncode(term));
        }
        return html.Raw(
            $"{System.Net.WebUtility.HtmlEncode(term)} " +
            $"<span class=\"term-hint\">({System.Net.WebUtility.HtmlEncode(meaning)})</span>");
    }
}
