using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ConsoleSearchTests
{
    [Theory]
    [InlineData("Dzwiek", "Dźwięk")]
    [InlineData("kontroler polaczenie", "Połączenie z kontrolerem")]
    [InlineData("  frEQUENce  ", "Fréquence de rafraîchissement")]
    [InlineData("grosse", "Größe")]
    [InlineData("audio reproduccion", "Reproducción de audio")]
    [InlineData("definicao", "Definição")]
    [InlineData("клави", "Клавиатура")]
    [InlineData("", "Game")]
    public void The_pad_can_find_names_without_diacritics(string input, string name) =>
        Assert.True(new ConsoleSearch(input).Matches(name));

    [Fact]
    public void Settings_rank_labels_before_categories_and_help_and_require_all_terms()
    {
        SearchEntry[] settings =
        [
            new("Wake", "TV", "HDR when available", 0), new("Timing", "TV HDR", "", 1),
            new("HDR mode", "TV", "", 2), new("HDR", "Other", "", 3)
        ];
        Assert.Equal([2, 1, 0], new ConsoleSearch("hdr tv").Results(settings).Select(row => row.Index));
        Assert.Equal(settings, new ConsoleSearch(" ").Results(settings));
        Assert.Empty(new ConsoleSearch("bluetooth").Results(settings));
    }

    [Theory]
    [InlineData("ABC", "AB")]
    [InlineData("", "")]
    [InlineData("x🕹️", "x")]
    [InlineData("Cafe\u0301", "Caf")]
    public void Pad_backspace_deletes_one_text_element(string value, string expected) =>
        Assert.Equal(expected, ConsoleSearch.Backspace(value));

    [Theory]
    [InlineData(true, "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ")]
    [InlineData(false, "ABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    public void Each_keyboard_has_complete_equal_width_rows(bool russian, string letters)
    {
        var rows = ConsoleSearch.Alphabet(russian);
        Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
        var all = string.Concat(rows);
        Assert.All(letters + "0123456789", ch => Assert.Contains(ch, all));
    }
}
