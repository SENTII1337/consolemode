using System.Globalization;

namespace ConsoleMode.Services;

internal sealed record SearchEntry(string Title, string Category, string Help, int Index);

/// <summary>Local, accent-insensitive search. The on-screen keyboard need
/// not expose every diacritic. Terms can match a label and its category.</summary>
internal sealed class ConsoleSearch(string? input)
{
    private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private readonly string[] _terms = Fold(input?.Trim() ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static string Fold(string value) => value.Replace('ł', 'l').Replace('Ł', 'L')
        .Replace("ß", "ss", StringComparison.OrdinalIgnoreCase);

    internal bool Matches(string name)
    {
        if (_terms.Length == 0) return true;
        var text = Fold(name);
        foreach (var term in _terms)
            if (Compare.IndexOf(text, term, Options) < 0) return false;
        return true;
    }

    private int Score(SearchEntry item)
    {
        var title = Fold(item.Title);
        var category = Fold(item.Category);
        var help = Fold(item.Help);
        var score = 0;
        foreach (var term in _terms)
        {
            var position = Compare.IndexOf(title, term, Options);
            if (position == 0) score += 4;
            else if (position > 0) score += 3;
            else if (Compare.IndexOf(category, term, Options) >= 0) score += 2;
            else if (Compare.IndexOf(help, term, Options) >= 0) score++;
            else return -1;
        }
        return score;
    }

    internal SearchEntry[] Results(IEnumerable<SearchEntry> options) => options
        .Select(item => (item, score: Score(item))).Where(row => row.score >= 0)
        .OrderByDescending(row => row.score).ThenBy(row => row.item.Index).Select(row => row.item).ToArray();

    internal static string Backspace(string value)
    {
        if (value.Length == 0) return "";
        return value[..StringInfo.ParseCombiningCharacters(value)[^1]];
    }

    internal static IReadOnlyList<string> Alphabet(bool cyrillic) => cyrillic
        ? ["1234567890-", "ЙЦУКЕНГШЩЗХ", "ФЫВАПРОЛДЖЭ", "ЯЧСМИТЬБЮЪЁ"]
        : ["1234567890", "QWERTYUIOP", "ASDFGHJKL-", "ZXCVBNM.,'"];
}
