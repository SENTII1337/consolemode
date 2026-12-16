using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class GameWindowRulesTests
{
    private static readonly string Root = Path.GetFullPath("Steam/steamapps/common/Test");
    private static readonly LibraryGame Game = new("steam:80", "Test", 80, InstallFolder: Root);
    private static readonly SwitchWindow First = new(7, "Title", "Game", Path.Combine(Root, "bin", "game.exe"),
        201, 202, 1111, "GameWindow");

    [Fact]
    public void A_game_folder_matches_only_real_descendants_and_keeps_distinct_windows()
    {
        var next = First with { Handle = 8, ProcessId = 203, ExePath = Path.Combine(Root.ToUpperInvariant(), "second.EXE") };
        var adjacent = First with { Handle = 10, ExePath = Path.Combine(Root + " 2", "game.exe") };
        var traversal = First with { Handle = 11, ExePath = Path.Combine(Root, "..", "game.exe") };
        var launcher = First with { Handle = 12, ExePath = Path.Combine(Root, "launcher.exe") };
        var result = GameWindowRules.Select([First, next, adjacent, traversal, launcher, First], [Game], [], GameKey.None);
        Assert.Equal([First, next], result);
    }

    [Fact]
    public void Custom_apps_require_a_full_path_and_a_verifiable_identity()
    {
        var other = First with { Handle = 8, ExePath = Path.Combine(Root, "game.exe") };
        var missing = First with { Handle = 9, Created = 0 };
        var relative = First with { Handle = 10, ExePath = "game.exe" };
        var empty = First with { Handle = 11, ExePath = null };
        var result = GameWindowRules.Select([other, missing, relative, empty, First], [], [First.ExePath!, "game.exe"], GameKey.None);
        Assert.Equal(First, Assert.Single(result));
        Assert.False(First.Matches(First with { Created = 1112 }));
        Assert.Empty(GameWindowRules.Select([First], [], [], GameKey.Steam(80)));
    }

    [Theory]
    [InlineData(true, false, false, false, false, -1, false, false, false, false)]
    [InlineData(true, false, true, true, true, 0, false, false, true, true)]
    [InlineData(true, true, true, false, false, 101, true, false, false, false)]
    [InlineData(true, true, false, true, true, 100, false, true, true, true)]
    [InlineData(false, false, false, false, false, -1, true, true, true, true)]
    public void Quick_view_only_shows_confirmed_controls(bool quick, bool display, bool modes, bool hdr, bool outputs,
        int volume, bool showMode, bool showHdr, bool showAudio, bool showVolume)
    {
        var options = new QuickMenuOptions(quick, display, modes, hdr, outputs, volume);
        Assert.Equal((showMode, showHdr, showAudio, showVolume),
            (options.ShowMode, options.ShowHdr, options.ShowAudio, options.ShowVolume));
    }
}
