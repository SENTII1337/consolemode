using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class DisplayPreferencesTests
{
    private const string Tv = @"MONITOR\SAM1234\DRIVER\0001";
    private static MonitorInfo Screen(string id, string name, bool on = true, bool primary = false) =>
        new() { Name = name, MonitorId = id, IsActive = on, IsPrimary = primary };
    private static DisplayModeOption Current => new() { UseCurrent = true, Key = "current" };
    private static SavedDisplayMode UHD => new() { Width = 3840, Height = 2160, Frequency = 120 };

    [Fact]
    public void The_first_run_keeps_the_existing_inactive_then_primary_preference()
    {
        var desk = Screen("desk", "D1", primary: true);
        var other = Screen("other", "D2");
        var tv = Screen(Tv, "D3", on: false);
        Assert.Same(tv, DisplayPreferences.Focus([other, desk, tv], ""));
        Assert.Same(desk, DisplayPreferences.Focus([other, desk], null));
        Assert.Same(other, DisplayPreferences.Focus([other], ""));
        Assert.Null(DisplayPreferences.Focus([], Tv));
    }

    [Fact]
    public void Clearing_the_game_screen_keeps_each_role_and_blocks_autostart_across_reload()
    {
        var desk = Screen("desk", "D1", primary: true);
        var second = Screen("second", "D2");
        var tv = Screen(Tv, "D3", on: false);
        var config = new AppConfig { FocusMonitor = Tv, HideMonitors = ["desk"] };
        DisplayPreferences.Update(config, [(desk, false, true, Current), (second, false, false, Current), (tv, false, false, Current)]);
        var saved = System.Text.Json.JsonSerializer.Serialize(config);
        var reloaded = System.Text.Json.JsonSerializer.Deserialize<AppConfig>(saved)!;
        var choice = DisplayPreferences.Focus([desk, second, tv], reloaded.FocusMonitor, reloaded.FocusMonitorCleared);
        Assert.Null(choice);
        Assert.False(DisplayPreferences.CanPrepare(choice, controlsTv: true));
        Assert.Equal(["desk"], reloaded.HideMonitors);

        DisplayPreferences.Update(reloaded, [(desk, false, true, Current), (second, true, false, Current), (tv, false, false, Current)]);
        Assert.False(reloaded.FocusMonitorCleared);
        Assert.Same(second, DisplayPreferences.Focus([desk, second, tv], reloaded.FocusMonitor, reloaded.FocusMonitorCleared));
    }

    [Fact]
    public void A_cleared_marker_never_wins_over_a_new_explicit_selection()
    {
        var desk = Screen("desk", "D1", primary: true);
        var tv = Screen(Tv, "D2");
        Assert.Same(tv, DisplayPreferences.Focus([desk, tv], Tv, cleared: true));
        var config = new AppConfig { FocusMonitorCleared = true };
        SetupWizard.Configure(config, Tv, Current, "bigPicture", false, ["desk", Tv], new());
        Assert.False(config.FocusMonitorCleared);
        Assert.Equal(Tv, config.FocusMonitor);
    }

    [Fact]
    public void A_missing_saved_screen_is_never_replaced_by_an_unrelated_inactive_monitor()
    {
        var desk = Screen("desk", "D1", primary: true);
        var other = Screen("other", "D2", on: false);
        var choice = DisplayPreferences.Focus([desk, other], Tv)!;
        Assert.True(choice.IsSavedOnly);
        Assert.False(choice.IsActive);
        Assert.Empty(choice.Name);
        Assert.Equal(Tv, choice.StableId);
        Assert.False(DisplayPreferences.CanPrepare(choice, controlsTv: false));
        Assert.True(DisplayPreferences.CanPrepare(choice, controlsTv: true));
        Assert.False(DisplayPreferences.CanPrepare(null, controlsTv: true));

        var attached = Screen(Tv.ToLowerInvariant(), "D4");
        Assert.Same(attached, DisplayPreferences.Focus([desk, other, attached], choice.StableId));
        Assert.True(DisplayPreferences.CanPrepare(attached, controlsTv: false));
    }

    [Fact]
    public void An_absent_display_number_cannot_be_used_to_wake_a_new_device()
    {
        var choice = DisplayPreferences.Focus([Screen("desk", @"\\.\DISPLAY1")], @"\\.\display2");
        Assert.True(choice!.IsSavedOnly);
        Assert.False(DisplayPreferences.CanPrepare(choice, controlsTv: true));
    }

    [Fact]
    public void An_unavailable_saved_mode_survives_reload_and_is_distinct_from_an_estimate()
    {
        var options = new List<DisplayModeOption> { Current, new() { Width = 1920, Height = 1080, Frequency = 60, Key = "1920x1080@60" } };
        var chosen = DisplayPreferences.SelectMode(options, UHD);
        Assert.Equal("3840x2160@120", chosen.Key);
        Assert.Equal("SavedModeSuffix", chosen.TextKey);
        Assert.False(chosen.UseCurrent);
        Assert.Contains("120 Hz", chosen.Text);
        Assert.Same(chosen, DisplayPreferences.SelectMode(options, UHD));
        Assert.Equal(3, options.Count);
        Assert.Same(options[0], DisplayPreferences.SelectMode(options, null));
        Assert.Same(options[0], DisplayPreferences.SelectMode(options, new() { Width = -1, Height = 1080 }));
    }

    [Fact]
    public void A_live_mode_keeps_its_label_and_a_legacy_rate_does_not_show_zero_dimensions()
    {
        var live = new DisplayModeOption { Key = UHD.Key, Width = 3840, Height = 2160, Frequency = 120 };
        var options = new List<DisplayModeOption> { Current, live };
        Assert.Same(live, DisplayPreferences.SelectMode(options, UHD));
        Assert.Null(live.TextKey);
        var rate = DisplayPreferences.SelectMode(options, new() { Frequency = 60 });
        Assert.StartsWith("60 Hz", rate.Text);
    }

    [Fact]
    public void Saving_another_option_keeps_the_missing_target_and_the_previous_mode_until_wake()
    {
        var desk = Screen("desk", "D1", primary: true);
        var offline = DisplayPreferences.Focus([desk], Tv)!;
        var config = new AppConfig { FocusMonitor = Tv, HideMonitors = ["desk"], MonitorModes = { [Tv] = UHD } };
        var choice = DisplayPreferences.SelectMode([Current], UHD);
        DisplayPreferences.Update(config, [(desk, false, true, Current), (offline, true, false, choice)]);
        Assert.Equal(Tv, config.FocusMonitor);
        Assert.Equal(["desk"], config.HideMonitors);
        var after = DesktopSnapshot.Resolve(config, [desk, Screen(Tv, "D5")]);
        Assert.Equal("D5", after.FocusMonitor);
        Assert.Equal("3840x2160@120", after.MonitorModes["D5"].Key);
    }

    [Fact]
    public void Editing_a_visible_display_preserves_unplugged_modes_and_roles_but_drops_unbound_numbers()
    {
        var config = new AppConfig
        {
            FocusMonitor = Tv,
            HideMonitors = [@"\\.\DISPLAY9", "unplugged", "desk"],
            MonitorModes = { ["desk"] = UHD, ["unplugged"] = UHD, [@"\\.\DISPLAY9"] = UHD }
        };
        DisplayPreferences.Update(config, [(Screen("desk", "D3"), true, false, Current)]);
        Assert.Equal("desk", config.FocusMonitor);
        Assert.Equal(["unplugged"], config.HideMonitors);
        Assert.Equal("unplugged", Assert.Single(config.MonitorModes).Key);
    }

    [Fact]
    public void Curtains_use_the_post_mode_layout_including_negative_coordinates_and_never_the_tv()
    {
        var tv = Active(Tv, "TV", 0, 0, true);
        var left = Active("desk", "D4", -1920, 0);
        var above = Active("side", "D3", 0, -1080);
        var config = new AppConfig { HideMonitors = ["desk", "DESK", "off", "side", Tv] };
        var ready = new ReadyGameScreen([tv, left, above, Screen("off", "D1", false)], tv, Rect());
        var rects = DisplayPreferences.CurtainBounds(config, ready, name => name switch
        {
            "TV" => Rect(),
            "D4" => Rect(-1920),
            "D3" => Rect(y: -1080),
            _ => throw new InvalidOperationException()
        });
        Assert.NotNull(rects);
        Assert.Equal(2, rects.Count);
        Assert.Contains(rects, r => r.X == -1920 && r.Y == 0);
        Assert.Contains(rects, r => r.X == 0 && r.Y == -1080);
    }

    [Theory]
    [InlineData(-1919, 0)] // even one pixel of overlap would cover the game
    [InlineData(0, 0)]
    [InlineData(1919, 1079)]
    [InlineData(0, -1079)]
    public void Overlapping_output_rejects_the_whole_curtain_set(int x, int y)
    {
        var tv = Active(Tv, "TV", 0, 0, true);
        var ready = new ReadyGameScreen([tv, Active("desk", "D1", 1920, 0), Active("side", "D2", x, y)], tv, Rect());
        var config = new AppConfig { HideMonitors = ["desk", "side"] };
        Assert.Null(DisplayPreferences.CurtainBounds(config, ready, name => name switch
        {
            "TV" => Rect(), "D1" => Rect(1920), _ => Rect(x, y)
        }));
    }

    [Theory]
    [InlineData("TV", true)]
    [InlineData("TV", false)]
    [InlineData("D1", true)]
    [InlineData("D1", false)]
    public void A_screen_moving_or_disappearing_while_queued_cancels_the_curtains(string changed, bool removed)
    {
        var tv = Active(Tv, "TV", 0, 0, true);
        var ready = new ReadyGameScreen([tv, Active("desk", "D1", -1920, 0)], tv, Rect());
        var config = new AppConfig { HideMonitors = ["desk"] };
        Assert.Null(DisplayPreferences.CurtainBounds(config, ready, name =>
            name == changed ? removed ? null : Rect(3840) : name == "TV" ? Rect() : Rect(-1920)));
    }

    private static ScreenRect Rect(int x = 0, int y = 0) => new() { X = x, Y = y, Width = 1920, Height = 1080 };
    private static MonitorInfo Active(string id, string name, int x, int y, bool primary = false) => new()
    {
        Name = name, MonitorId = id, IsActive = true, IsPrimary = primary,
        ActiveLayout = new LayoutEntry(name, id, "", 32, 1920, 1080, 60, x, y)
    };

    [Fact]
    public void Hide_uses_only_active_unambiguous_nonprimary_devices_from_the_post_wake_list()
    {
        var tv = Screen(Tv, "D1", primary: true);
        var config = new AppConfig { HideMonitors = ["desk", "DESK", "off", "absent", "D3", Tv, "clone"] };
        var ready = new ReadyGameScreen([tv, Screen("desk", "D4"), Screen("off", "D2", false),
            Screen("unrelated", "D3"), Screen("clone", "D5"), Screen("another", "D5")], tv, new ScreenRect());
        Assert.Equal(["D4"], DisplayPreferences.ActiveToHide(config, ready));
    }
}
