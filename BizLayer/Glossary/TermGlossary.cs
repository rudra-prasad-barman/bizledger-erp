using System.Text.Json;

namespace BizLayer.Glossary;

public sealed class TermGlossary
{
    private readonly IReadOnlyDictionary<string,string> _terms;

    public TermGlossary(string json)
    {
        _terms = JsonSerializer.Deserialize<Dictionary<string,string>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive=true })
            ?? new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    }

    public static TermGlossary FromJsonFile(string path)
    {
        if (!File.Exists(path))
        {
            return new TermGlossary("{}");
        }
        return new TermGlossary(File.ReadAllText(path));
    }

    public bool TryGet(string term, out string meaning) =>
        _terms.TryGetValue(term.Trim(), out meaning!);

    public string Render(string term)
    {
        return TryGet(term, out var meaning)
            ? $"{term} ({meaning})"
            : term;
    }
}
