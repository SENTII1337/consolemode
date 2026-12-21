using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameLibraryTests
{
    [Theory]
    [InlineData("steam://run/42", "steam://run/42")]
    [InlineData("STEAM://rungameid/730/", "steam://run/730")]
    [InlineData("playnite://playnite/start/64F78CD1-0B00-4271-A9E1-89ABC55F66CC", "playnite://playnite/start/64f78cd1-0b00-4271-a9e1-89abc55f66cc")]
    public void Legacy_shortcuts_keep_their_canonical_target(string url, string canonical)
    {
        var settings = GameLibrary.Normalize(new() { Shortcuts = [new("game", url), new("copy", canonical)] });
        Assert.Equal(new GameShortcut("game", canonical), Assert.Single(settings.Shortcuts));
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
    [InlineData("steam://run/42//-option/")]
    public void Never_keep_arbitrary_commands_or_parameters_from_old_shortcuts(string url) =>
        Assert.Empty(GameLibrary.Normalize(new() { Shortcuts = [new("game", url)] }).Shortcuts);

    [Fact]
    public void Legacy_preferences_keep_their_limits_and_do_not_mutate_the_loaded_object()
    {
        var saved = new LibraryPreferences
        {
            StartPage = "library",
            Favorites = Enumerable.Range(1, 4200).Select(i => $"steam:{i}").ToList(),
            Shortcuts = Enumerable.Range(1, 600).Select(i => new GameShortcut($"Game {i}", $"steam://run/{i}")).ToList()
        };
        var migrated = GameLibrary.Normalize(saved);
        Assert.Equal(4096, migrated.Favorites.Count);
        Assert.Equal(512, migrated.Shortcuts.Count);
        Assert.Equal("home", migrated.StartPage);
        migrated.HistoryEnabled = true;
        Assert.False(saved.HistoryEnabled);
        Assert.Equal("library", saved.StartPage);
        Assert.Equal(4200, saved.Favorites.Count);
        Assert.Equal(600, saved.Shortcuts.Count);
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
            Assert.Equal("home", loaded.Library.StartPage);
            Assert.True(loaded.Library.HistoryEnabled);
            Assert.Single(loaded.Library.Shortcuts);
            Assert.Equal(["steam:5"], loaded.Library.Favorites);
        }
        finally { folder.Delete(true); }
    }
}
