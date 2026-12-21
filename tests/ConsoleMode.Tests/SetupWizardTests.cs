using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SetupWizardTests
{
    [Theory]
    [InlineData(TvControlConfig.None, false, false, false, TvControlConfig.None)]
    [InlineData(TvControlConfig.None, true, true, true, TvControlConfig.Samsung)]
    [InlineData(TvControlConfig.None, false, true, false, TvControlConfig.None)]
    [InlineData(TvControlConfig.AndroidTv, true, true, false, TvControlConfig.AndroidTv)]
    [InlineData(TvControlConfig.Samsung, false, false, true, TvControlConfig.Samsung)]
    public void Samsung_setup_respects_a_previous_opt_out_and_other_tv_providers(
        string current, bool firstRun, bool detected, bool expected, string provider)
    {
        var enabled = SetupWizard.SuggestSamsung(current, firstRun, detected);
        Assert.Equal(expected, enabled);
        Assert.Equal(provider, SetupWizard.TvProvider(current, enabled));
        Assert.Equal(TvControlConfig.Samsung, SetupWizard.TvProvider(current, true));
    }

    [Theory]
    [InlineData(false, true, false, false, true)]
    [InlineData(true, true, false, false, false)]
    [InlineData(false, false, false, false, false)]
    [InlineData(false, true, true, false, false)]
    [InlineData(false, true, false, true, false)]
    public void Offers_only_unfinished_setup_in_an_idle_interactive_window(bool done, bool interactive, bool active, bool busy, bool expected) =>
        Assert.Equal(expected, SetupWizard.ShouldOffer(done, interactive, active, busy));

    [Fact]
    public void Completion_survives_reload_and_monitor_migration()
    {
        Assert.False(JsonSerializer.Deserialize<AppConfig>("{}")!.SetupWizardDone);
        var saved = new AppConfig { SetupWizardDone = true };
        var loaded = JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(saved))!;
        Assert.True(loaded.WithMonitors("new-tv", [], []).SetupWizardDone);
    }

    [Fact]
    public void Finish_saves_selected_mode_display_and_launcher_without_losing_other_settings()
    {
        var config = new AppConfig { HdrEnable = true, AudioDeviceId = "audio", HomeShortcut = 100 };
        var tv = new TvControlConfig { Provider = TvControlConfig.Samsung, SamsungDeviceId = "tv-id" };
        SetupWizard.Configure(config, "tv", new() { Width = 3840, Height = 2160, Frequency = 120 },
            "playnite", true, ["desk", "tv"], tv);
        Assert.Equal("tv", config.FocusMonitor);
        Assert.Equal(["desk"], config.HideMonitors);
        Assert.Equal(120, config.MonitorModes["tv"].Frequency);
        Assert.Equal("playnite", config.FullscreenMode);
        Assert.Same(tv, config.Tv);
        Assert.True(config.HdrEnable);
        Assert.Equal("audio", config.AudioDeviceId);
        Assert.Equal(100, config.HomeShortcut);
        Assert.True(config.SetupWizardDone);
    }

    [Fact]
    public void Current_mode_removes_previous_override_and_custom_launcher_uses_its_own_settings()
    {
        var config = new AppConfig
        {
            MonitorModes = new() { ["tv"] = new() { Frequency = 60 }, ["desk"] = new() { Frequency = 144 } },
            CustomApps = [new() { Id = "2", Path = "launcher.exe", Arguments = "--fullscreen", WatchProcess = "game", WorkingDirectory = "game-folder", LauncherMouse = true }],
            HideMonitors = ["desk"]
        };
        SetupWizard.Configure(config, "tv", new() { UseCurrent = true }, CustomApp.EntryMode("2"), false, ["tv", "desk"], new());
        Assert.False(config.MonitorModes.ContainsKey("tv"));
        Assert.Equal(144, config.MonitorModes["desk"].Frequency);
        Assert.Empty(config.HideMonitors);
        Assert.Equal(CustomApp.Mode, config.FullscreenMode);
        Assert.Equal("2", config.CustomAppId);
        Assert.Equal("launcher.exe", config.CustomAppPath);
        Assert.Equal("--fullscreen", config.CustomAppArguments);
        Assert.Equal("game", config.CustomAppWatchProcess);
        Assert.Equal("game-folder", config.CustomAppWorkingDirectory);
        Assert.True(config.CustomAppLauncherMouse);
    }
}
