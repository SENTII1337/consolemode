using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameSettingsTests
{
    [Theory]
    [InlineData("library")]
    [InlineData("favorites")]
    [InlineData("home")]
    [InlineData("unknown")]
    public void Old_start_pages_open_Home_and_keep_saved_data_on_an_unrelated_edit(string page)
    {
        var directory = Directory.CreateTempSubdirectory("ConsoleMode.GameSettings.");
        try
        {
            var path = Path.Combine(directory.FullName, "config.json");
            var store = new ConfigStore(path, new JsonSerializerOptions(), _ => { });
            var saved = new AppConfig
            {
                FullscreenMode = "playnite",
                FocusMonitor = "tv",
                Library = new()
                {
                    StartPage = page, Sort = "recent", HistoryEnabled = true,
                    Favorites = ["steam:42"], Shortcuts = [new("Demo", "steam://run/42")]
                },
                GameProfiles = [new() { SteamAppId = 42, Name = "Demo", FpsLimit = 0, Hdr = false, LaunchArguments = "-old" }]
            };
            saved.ConfirmedSetup = saved.SetupKey;
            File.WriteAllText(path, JsonSerializer.Serialize(saved));
            var config = store.Load(2);
            Assert.Equal("home", config.Library.StartPage);
            config.InterfaceSounds = !config.InterfaceSounds;
            store.Save(config);
            var next = store.Load(2);
            Assert.Equal("home", next.Library.StartPage);
            Assert.Equal("playnite", next.FullscreenMode);
            Assert.Equal(saved.SetupKey, next.ConfirmedSetup);
            Assert.True(next.Library.HistoryEnabled);
            Assert.Equal("recent", next.Library.Sort);
            Assert.Equal(["steam:42"], next.Library.Favorites);
            Assert.Equal(new GameShortcut("Demo", "steam://run/42"), Assert.Single(next.Library.Shortcuts));
            var profile = Assert.Single(next.GameProfiles);
            Assert.Equal(42, profile.SteamAppId);
            Assert.Equal(0, profile.FpsLimit);
            Assert.False(profile.Hdr);
            Assert.Equal("-old", profile.LaunchArguments);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Native_settings_can_manage_profiles_but_do_not_offer_the_retired_opening_page()
    {
        Assert.True(ConsoleMenuSession.CanOpenPicker("profiles", active: true, native: true));
        Assert.False(ConsoleMenuSession.CanOpenPicker("profiles", active: true, native: false));
        Assert.False(ConsoleMenuSession.CanOpenPicker("startpage", active: true, native: true));
    }

    [Fact]
    public void Settings_list_uses_the_same_record_as_the_engine_and_keeps_real_names()
    {
        GameProfile[] saved =
        [
            new() { SteamAppId = 42, Name = "Game", Hdr = false, LaunchArguments = "-local" },
            new() { SteamAppId = 42, Name = "Stale", FpsLimit = 45 },
            new() { SteamAppId = 3, Name = "GAME", Hdr = false },
            new() { SteamAppId = 7, Name = " " },
            new() { SteamAppId = 8, Name = "Other" },
            new() { Name = "Invalid" }
        ];
        var choices = GameProfiles.SettingsChoices(saved, id => $"Steam {id}", "Profile");
        Assert.Equal([42, 3, 7, 8], choices.Select(c => c.Key.SteamAppId));
        Assert.StartsWith("Steam 42", choices[0].DisplayName);
        Assert.StartsWith("Steam 3", choices[1].DisplayName);
        Assert.Equal("Steam 7", choices[2].DisplayName);
        Assert.Equal("Other", choices[3].DisplayName);
        Assert.Equal("Game", saved[0].Name);
        Assert.Equal(" ", saved[3].Name);
        foreach (var choice in choices)
        {
            Assert.Same(GameProfiles.Find(saved, choice.Key), choice.Saved);
            Assert.DoesNotContain("-local", choice.DisplayName);
        }
    }

    [Fact]
    public void Custom_profile_labels_are_distinct_and_stable_across_reordering_without_showing_paths()
    {
        GameProfile[] saved =
        [
            new() { Name = "Demo", ExecutableId = GameKey.Program(@"C:\First\game.exe").ExecutableId },
            new() { Name = "Demo", ExecutableId = GameKey.Program(@"D:\Second\game.exe").ExecutableId },
            new() { Name = "", ExecutableId = GameKey.Program(@"C:\Other\test.exe").ExecutableId }
        ];
        var first = GameProfiles.SettingsChoices(saved, id => $"Steam {id}", "Profile");
        var second = GameProfiles.SettingsChoices(saved.Reverse(), id => $"Steam {id}", "Profile");
        Assert.Equal(3, first.Select(c => c.DisplayName).Distinct().Count());
        Assert.Contains("Profile", first[2].DisplayName);
        foreach (var choice in first)
        {
            Assert.Equal(choice.DisplayName, second.Single(c => c.Key == choice.Key).DisplayName);
            Assert.DoesNotContain(choice.Saved.ExecutableId!, choice.DisplayName);
            Assert.DoesNotContain(@":\", choice.DisplayName);
        }
    }
}
