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
        Assert.Equal(name, Assert.Single(new ConsoleSearch(input).Results([new(name, "", "", 0)])).Title);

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
        Assert.Equal((expected, expected.Length), ConsoleSearch.Edit(value, value.Length, 0, null, 120));

    [Theory]
    [InlineData("HXR", 1, 1, "D", "HDR", 2)]
    [InlineData("HR", 1, 0, "D", "HDR", 2)]
    [InlineData("HDR", 0, 0, null, "HDR", 0)]
    [InlineData("ABCD", 2, 0, null, "ACD", 1)]
    [InlineData("ABCD", 1, 2, null, "AD", 1)]
    [InlineData("ABCD", 0, 4, "Я", "Я", 1)]
    [InlineData("A🕹️B", 4, 0, null, "AB", 1)]
    [InlineData("A🕹️B", 2, 1, "X", "AXB", 2)]
    [InlineData("Cafe\u0301 TV", 5, 0, null, "Caf TV", 3)]
    public void On_screen_keys_use_the_caret_and_selection(string text, int start, int count,
        string? key, string expected, int caret) =>
        Assert.Equal((expected, caret), ConsoleSearch.Edit(text, start, count, key, 120));

    [Fact]
    public void A_full_query_can_still_replace_selected_text()
    {
        Assert.Equal(("HDR", 2), ConsoleSearch.Edit("HXR", 1, 1, "D", 3));
        Assert.Equal(("HDR", 1), ConsoleSearch.Edit("HDR", 1, 0, "D", 3));
    }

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
