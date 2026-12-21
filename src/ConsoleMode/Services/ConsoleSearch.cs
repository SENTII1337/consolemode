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

    // TextBox selections use UTF-16 offsets. Keep a combined accent or emoji
    // together even when the selection ends inside a text element.
    internal static (string Text, int Caret) Edit(string value, int start, int count, string? key, int limit)
    {
        start = Math.Clamp(start, 0, value.Length);
        count = Math.Clamp(count, 0, value.Length - start);
        int end = start + count;
        if (key is null || start < value.Length)
        {
            var boundaries = StringInfo.ParseCombiningCharacters(value);
            end = boundaries.FirstOrDefault(offset => offset >= end, value.Length);
            if (count > 0) start = boundaries.LastOrDefault(offset => offset <= start);
            else if (key is null) start = boundaries.LastOrDefault(offset => offset < start);
            else start = end;
        }
        key ??= "";
        if (value.Length - (end - start) + key.Length > limit) return (value, start);
        return (string.Concat(value.AsSpan(0, start), key, value.AsSpan(end)), start + key.Length);
    }

    internal static IReadOnlyList<string> Alphabet(bool cyrillic) => cyrillic
        ? ["1234567890-", "ЙЦУКЕНГШЩЗХ", "ФЫВАПРОЛДЖЭ", "ЯЧСМИТЬБЮЪЁ"]
        : ["1234567890", "QWERTYUIOP", "ASDFGHJKL-", "ZXCVBNM.,'"];
}
