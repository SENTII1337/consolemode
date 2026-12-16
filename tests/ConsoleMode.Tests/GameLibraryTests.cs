using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameLibraryTests
{
    [Theory]
    [InlineData("library", "library")]
    [InlineData("favorites", "favorites")]
    [InlineData("home", "home")]
    [InlineData("steam://run/82", "home")]
    [InlineData(null, "home")]
    public void Start_pages_never_replace_recovery_or_start_a_game(string? input, string page)
    {
        Assert.Equal(page, GameLibrary.StartPage(input));
        Assert.Equal("home", GameLibrary.StartPage(input, needsAttention: true));
        Assert.Equal("home", GameLibrary.Normalize(null).StartPage);
    }

    [Fact]
    public void Library_launch_never_replaces_the_default_launcher_or_resets_confirmation()
    {
        var saved = new AppConfig { FullscreenMode = "playnite", FocusMonitor = "tv" };
        var session = saved.ForLauncher(ConsoleMenuSession.Mode);
        Assert.Equal(saved.SetupKey, session.SetupKey);
        Assert.Equal("playnite", saved.FullscreenMode);
        Assert.Equal(ConsoleMenuSession.Mode, session.FullscreenMode);
    }

    [Theory]
    [InlineData("steam://run/42", "steam://run/42")]
    [InlineData("STEAM://rungameid/730/", "steam://run/730")]
    [InlineData("playnite://playnite/start/64F78CD1-0B00-4271-A9E1-89ABC55F66CC", "playnite://playnite/start/64f78cd1-0b00-4271-a9e1-89abc55f66cc")]
    public void Rebuilds_a_canonical_launch_target_from_an_explicit_shortcut(string url, string canonical)
    {
        var shortcut = GameLibrary.Import($"[InternetShortcut]\r\nURL={url}\r\nIconFile=unused.exe", "game");
        Assert.Equal(canonical, shortcut?.LaunchUri);
    }

    [Theory]
    [InlineData("steam://run/0")]
    [InlineData("steam://run/7?cmd=other")]
    [InlineData("steam://run/123/extra")]
    [InlineData("file:///C:/bad.exe")]
    [InlineData("steam://run/42\nURL=https://example.com")]
    [InlineData("https://example.com/start")]
    [InlineData("playnite://playnite/start/00000000-0000-0000-0000-000000000000")]
    [InlineData("playnite://playnite/start/../123")]
    [InlineData("playnite://other/start/64f78cd1-0b00-4271-a9e1-89abc55f66cc")]
    public void Never_pass_arbitrary_commands_or_parameters_from_an_import_to_the_shell(string url) =>
        Assert.Null(GameLibrary.Import($"[InternetShortcut]\nURL={url}", "game"));

    [Fact]
    public void Search_sort_and_favorites_keep_the_installed_entry_over_a_duplicate_shortcut()
    {
        LibraryGame[] games = [new("steam:1", "Zeta", 1, "installed.acf", 100), new("steam:2", "Alpha", 2),
            new("steam:1", "Copy", 1)];
        var prefs = new LibraryPreferences { Favorites = ["steam:1", "stale"] };
        Assert.Equal(["Alpha", "Zeta"], GameLibrary.View(games, prefs, "", false).Select(g => g.Name));
        Assert.Equal("Zeta", Assert.Single(GameLibrary.View(games, prefs, "ET", true)).Name);
        prefs.Sort = "favorites";
        Assert.Equal("installed.acf", GameLibrary.View(games, prefs, "", false)[0].Manifest);
        prefs.Sort = "recent";
        Assert.Equal(1, GameLibrary.View(games, prefs, null, false)[0].AppId);
        Assert.Equal(2, GameLibrary.View(games, prefs, "", false, new Dictionary<string, long> { ["steam:2"] = 200 })[0].AppId);
    }

    [Fact]
    public void Absent_or_malformed_library_settings_preserve_profiles_and_shortcuts()
    {
        var folder = Directory.CreateTempSubdirectory("ConsoleMode.LibConfig.");
        try
        {
            var path = Path.Combine(folder.FullName, "config.json");
            var store = new ConfigStore(path, new() { PropertyNameCaseInsensitive = true }, _ => { });
            File.WriteAllText(path, """{"homeShortcut":32,"gameProfiles":[{"steamAppId":42,"fpsLimit":90}]}""");
            var config = store.Load(1);
            Assert.False(config.Library.HistoryEnabled);
            Assert.Empty(config.Library.Favorites);
            config.Library = new()
            {
                Sort = "unknown", StartPage = "favorites", HistoryEnabled = true,
                Shortcuts = [new("Bad", "file:///test"), null!, new("Play", "steam://run/5")],
                Favorites = [null!, "steam:5", "steam:5"]
            };
            store.Save(config);
            var loaded = store.Load(1);
            Assert.Equal(32, loaded.HomeShortcut);
            Assert.Equal(90, Assert.Single(loaded.GameProfiles).FpsLimit);
            Assert.Equal("name", loaded.Library.Sort);
            Assert.Equal("favorites", loaded.Library.StartPage);
            Assert.True(loaded.Library.HistoryEnabled);
            Assert.Single(loaded.Library.Shortcuts);
            Assert.Equal(["steam:5"], loaded.Library.Favorites);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void Unknown_or_another_steam_id_never_confirms_a_launch_or_ends_a_game_on_its_own()
    {
        var launch = new LibraryPlayback(new("steam:42", "Game", 42), 1000);
        Assert.Equal(GamePhase.Launching, launch.Observe(123, 2000));
        Assert.Equal(GamePhase.Launching, launch.Observe(null, 3000));
        Assert.Equal(GamePhase.Running, launch.Observe(42, 4000));
        Assert.Equal(GamePhase.Running, launch.Observe(0, 5000));
        Assert.Equal(GamePhase.Running, launch.Observe(null, 6000));
        Assert.Equal(GamePhase.Running, launch.Observe(42, 7000));
        Assert.Equal(GamePhase.Running, launch.Observe(0, 8000));
        Assert.Equal(GamePhase.Stopped, launch.Observe(0, 10000));
    }

    [Fact]
    public void An_unconfirmed_launch_times_out_without_claiming_a_game_was_played()
    {
        var launch = new LibraryPlayback(new("steam:42", "Game", 42), 1000);
        Assert.Equal(GamePhase.Unconfirmed, launch.Observe(0, 91000));
        Assert.Equal(GamePhase.Unconfirmed, launch.Observe(42, 92000));
    }

    [Fact]
    public void Losing_Steam_reads_is_neither_a_permanent_launch_lock_nor_a_return_to_Home()
    {
        var playback = new LibraryPlayback(new("steam:42", "Game", 42), 0);
        Assert.Equal(GamePhase.Running, playback.Observe(42, 1000));
        Assert.Equal(GamePhase.Running, playback.Observe(null, 89_000));
        Assert.Equal(GamePhase.Running, playback.Observe(42, 90_000));
        Assert.Equal(GamePhase.Running, playback.Observe(null, 120_000));
        Assert.Equal(GamePhase.Unconfirmed, playback.Observe(null, 180_000));
        Assert.False(playback.MayReopen(() => throw new Exception()));
    }

    [Fact]
    public void A_different_game_or_a_restart_during_display_lookup_never_takes_focus()
    {
        var first = new LibraryPlayback(new("steam:42", "Game", 42), 0);
        first.Observe(42, 1000);
        Assert.Equal(GamePhase.Running, first.Observe(0, 4000));
        Assert.Equal(GamePhase.Running, first.Observe(1001, 9000));
        Assert.Equal(GamePhase.Unconfirmed, first.Observe(1001, 14_000));
        Assert.False(first.MayReopen(() => 0));
        var second = new LibraryPlayback(first.Game, 0);
        second.Observe(42, 1000);
        second.Observe(0, 9000);
        Assert.Equal(GamePhase.Stopped, second.Observe(0, 14_000));
        Assert.False(second.MayReopen(() => null));
        Assert.False(second.MayReopen(() => 42));
        Assert.False(second.MayReopen(() => 1001));
        Assert.True(second.MayReopen(() => 0));
    }

    [Fact]
    public void A_stale_registry_value_after_a_client_crash_cannot_keep_a_launch_busy()
    {
        var checks = 0;
        var client = false;
        var playback = new LibraryPlayback(new("steam:42", "Game", 42), 0,
            () => { checks++; return client; });
        Assert.Equal(GamePhase.Launching, playback.Observe(42, 1000));
        Assert.Equal(GamePhase.Launching, playback.Observe(42, 2500));
        Assert.Equal(1, checks);
        client = true;
        Assert.Equal(GamePhase.Running, playback.Observe(42, 6100));
        for (var now = 7000; now < 36000; now += 1000) playback.Observe(42, now);
        Assert.Equal(2, checks);
        client = false;
        Assert.Equal(GamePhase.Running, playback.Observe(42, 40_000));
        Assert.Equal(GamePhase.Unconfirmed, playback.Observe(42, 130_000));
        Assert.False(playback.MayReopen(() => 0));
    }
}
