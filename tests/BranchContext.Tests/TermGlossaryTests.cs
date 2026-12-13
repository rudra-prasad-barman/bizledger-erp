using BizLayer.Glossary;

namespace BranchContext.Tests;

public sealed class TermGlossaryTests
{
    [Fact]
    public void Glossary_renders_starter_terms()
    {
        var glossary = new TermGlossary("""
            {"Gross Profit":"Profit before shop running costs","Voucher":"Entry / bill / receipt record"}
            """);

        Assert.True(glossary.TryGet("Gross Profit", out var meaning));
        Assert.Equal("Profit before shop running costs", meaning);
        Assert.Equal("Gross Profit (Profit before shop running costs)", glossary.Render("Gross Profit"));
    }

    [Fact]
    public void Unknown_terms_remain_formal()
    {
        var glossary = new TermGlossary("{}");
        Assert.Equal("Invoice", glossary.Render("Invoice"));
    }
}
