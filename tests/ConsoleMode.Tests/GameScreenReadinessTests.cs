using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameScreenReadinessTests
{
    private static MonitorInfo Screen(string name, bool primary = false, string id = "tv", bool active = true) => new()
    {
        Name = name, MonitorId = id, IsPrimary = primary, IsActive = active,
        ActiveLayout = active ? new LayoutEntry(name, id, "", 32, 3840, 2160, 120, 0, 0) : null
    };

    private static readonly ScreenRect Bounds = new() { Width = 3840, Height = 2160 };

    [Fact]
    public void Placement_follows_the_selected_display_after_another_screen_takes_its_number()
    {
        var state = new ConsoleRuntimeState { FocusMonitor = "A", FocusMonitorId = "tv", FocusMonitorRect = Bounds };
        var tv = new MonitorInfo
        {
            Name = "B", MonitorId = "TV", IsActive = true,
            ActiveLayout = new LayoutEntry("B", "TV", "", 32, 2160, 3840, 120, -2160, -350, 1)
        };
        var rotated = new ScreenRect { X = -2160, Y = -350, Width = 2160, Height = 3840 };
        List<string> requests = [];
        var actual = GameScreenReadiness.Placement(state, [Screen("A", true, "desk"), tv],
            name => { requests.Add(name); return rotated; });
        Assert.Equal(["B"], requests);
        Assert.Same(rotated, actual);
        Assert.Same(actual, state.FocusMonitorRect);
        Assert.Equal("B", state.FocusMonitor);
        Assert.Equal("TV", state.FocusMonitorId);
    }

    [Fact]
    public void A_missing_inactive_or_ambiguous_target_clears_stale_coordinates_without_a_GDI_lookup()
    {
        MonitorInfo[][] unavailable =
        [
            [], [Screen("A", true, "desk")], [Screen("A", active: false)],
            [Screen("A"), Screen("B")], [Screen("A"), Screen("A", id: "clone")],
            [new MonitorInfo { Name = "A", MonitorId = "tv", IsActive = true, Width = 3840, Height = 2160 }]
        ];
        foreach (var screens in unavailable)
        {
            var state = new ConsoleRuntimeState { FocusMonitor = "A", FocusMonitorId = "tv", FocusMonitorRect = Bounds };
            Assert.Null(GameScreenReadiness.Placement(state, screens, _ => throw new InvalidOperationException()));
            Assert.Null(state.FocusMonitorRect);
            Assert.Equal("tv", state.FocusMonitorId);
            Assert.Same(Bounds, GameScreenReadiness.Placement(state, [Screen("C")], _ => Bounds));
            Assert.Equal("C", state.FocusMonitor);
        }
    }

    [Fact]
    public void A_legacy_number_is_pinned_on_first_use_and_cannot_follow_a_replacement_screen()
    {
        var state = new ConsoleRuntimeState { FocusMonitor = "A" };
        Assert.Same(Bounds, GameScreenReadiness.Placement(state, [Screen("A")], _ => Bounds));
        Assert.Equal("tv", state.FocusMonitorId);
        Assert.Null(GameScreenReadiness.Placement(state, [Screen("A", id: "desk")], _ => Bounds));
        Assert.Null(state.FocusMonitorRect);
    }

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(1, 0, 3840, 2160)]
    [InlineData(0, -1, 3840, 2160)]
    [InlineData(0, 0, 3840, 0)]
    public void An_inconsistent_layout_never_uses_the_previous_screen_rectangle(int x, int y, int width, int height)
    {
        var state = new ConsoleRuntimeState { FocusMonitor = "A", FocusMonitorId = "tv", FocusMonitorRect = Bounds };
        var changed = new ScreenRect { X = x, Y = y, Width = width, Height = height };
        Assert.Null(GameScreenReadiness.Placement(state, [Screen("A")], _ => changed));
        Assert.Null(state.FocusMonitorRect);
        Assert.Null(GameScreenReadiness.Placement(state, [Screen("B")], _ => null));
        Assert.Equal("A", state.FocusMonitor);
    }

    [Fact]
    public void The_first_enable_targets_the_display_that_just_appeared()
    {
        var elapsed = 0;
        List<string> writes = [];
        Assert.True(GameScreenReadiness.EnsureActive("tv",
            () => elapsed < 4800 ? [Screen("A", true, "desk")] :
                [Screen("B", true, "desk"), Screen("A", active: writes.Count > 0)],
            writes.Add, () => Assert.Fail("Unexpected topology change"), ms => elapsed += ms));
        Assert.Equal(["A"], writes);
        Assert.Equal(5200, elapsed);
    }

    [Theory]
    [InlineData(true, 3, 0)]
    [InlineData(false, 2, 1)]
    public void Extend_all_cannot_reconnect_an_unrelated_device(bool otherInactive, int expectedEnables, int expectedExtensions)
    {
        var elapsed = 0;
        var extensions = 0;
        List<string> writes = [];
        Assert.False(GameScreenReadiness.EnsureActive("tv",
            () => [Screen("A", true, "desk"), Screen("B", active: false), Screen("C", id: "spare", active: !otherInactive)],
            writes.Add, () => extensions++, ms => elapsed += ms));
        Assert.Equal(expectedEnables, writes.Count);
        Assert.All(writes, n => Assert.Equal("B", n));
        Assert.Equal(expectedExtensions, extensions);
        Assert.Equal(11200, elapsed);
    }

    [Fact]
    public void No_topology_change_is_requested_without_a_unique_target()
    {
        var elapsed = 0;
        Assert.False(GameScreenReadiness.EnsureActive("tv",
            () => elapsed < 2000 ? [] : [Screen("A", active: false), Screen("B", active: false)],
            _ => Assert.Fail("Ambiguous display"), () => Assert.Fail("Unexpected topology change"), ms => elapsed += ms));
        Assert.Equal(11200, elapsed);
    }

    [Fact]
    public void A_ready_4k_primary_needs_no_write_or_delay()
    {
        MonitorInfo[] screens = [Screen("A", true)];
        var ready = GameScreenReadiness.Wait("tv", () => screens, _ => Bounds,
            _ => Assert.Fail("Unnecessary promotion"), _ => Assert.Fail("Unnecessary sleep"));
        Assert.Same(screens, ready!.Screens);
        Assert.Same(screens[0], ready.Monitor);
        Assert.Same(Bounds, ready.Bounds);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(250, 250)]
    [InlineData(5000, 500)]
    public void Detaching_waits_only_while_the_expected_desktop_is_still_active(int disappearsAt, int expectedWait)
    {
        var waited = 0;
        var layout = GameScreenReadiness.Wait("tv",
            () => [Screen("B", true), Screen("A", id: "desk", active: waited < disappearsAt), Screen("C", id: "other")],
            _ => Bounds, null, ms => waited += ms, ["DESK"]);
        Assert.NotNull(layout);
        Assert.Equal(expectedWait, waited);
    }

    [Fact]
    public void A_reused_desktop_number_does_not_hold_up_the_renumbered_game_screen()
    {
        var waited = 0;
        var layout = GameScreenReadiness.Wait("tv", () => waited == 0
                ? [Screen("B", true), Screen("A", id: "desk")]
                : [Screen("A", true), Screen("B", id: "other")],
            name => name == "A" ? Bounds : null, null, ms => waited += ms, ["desk"]);
        Assert.Equal("A", layout!.Monitor.Name);
        Assert.Equal(250, waited);
    }

    [Fact]
    public void Detaching_does_not_waive_the_primary_requirement_or_accept_an_adjacent_display()
    {
        var waited = 0;
        Assert.Null(GameScreenReadiness.Wait("tv", () => [Screen("A", true, id: "other")],
            _ => Bounds, _ => Assert.Fail("Unrelated monitor"), ms => waited += ms, ["desk"]));
        Assert.Equal(5000, waited);
    }

    [Fact]
    public void A_second_primary_request_follows_the_tv_after_renumbering()
    {
        List<string> writes = [];
        var elapsed = 0;
        var ready = GameScreenReadiness.Wait("tv",
            () => elapsed < 500 ? [Screen("A"), Screen("B", true, "desk")] :
                [Screen("B", writes.Count == 2), Screen("A", writes.Count < 2, "desk")],
            name => name == "B" ? Bounds : null, writes.Add, ms => elapsed += ms);
        Assert.Equal(["A", "B"], writes);
        Assert.Equal("B", ready!.Monitor.Name);
        Assert.Equal(2250, elapsed);
    }

    [Fact]
    public void A_read_only_check_never_makes_the_desktop_primary_or_uses_a_stale_rectangle()
    {
        var elapsed = 0;
        var ready = GameScreenReadiness.Wait("tv",
            () => [Screen("A", elapsed >= 500)], _ => elapsed >= 1000 ? Bounds : null, null, ms => elapsed += ms);
        Assert.Same(Bounds, ready!.Bounds);
        Assert.Equal(1000, elapsed);
    }

    [Fact]
    public void An_ambiguous_offline_or_missing_tv_is_never_promoted()
    {
        MonitorInfo[][] scenarios =
        [
            [], [Screen("A", id: "desk")], [Screen("A", active: false)],
            [Screen("A"), Screen("B", id: "TV")], [Screen("A"), Screen("A", id: "desk")],
            [Screen("A", true), Screen("B", true, "desk")],
            [new() { Name = "A", MonitorId = "tv", IsActive = true, Width = 3840, Height = 2160 }]
        ];
        foreach (var screens in scenarios)
        {
            var elapsed = 0;
            Assert.Null(GameScreenReadiness.Wait("tv", () => screens, _ => Bounds,
                _ => Assert.Fail("Unsafe promotion"), ms => elapsed += ms));
            Assert.Equal(5000, elapsed);
        }
    }

    [Fact]
    public void Failed_promotion_is_bounded_even_if_the_driver_accepts_the_request()
    {
        var writes = 0;
        var elapsed = 0;
        Assert.Null(GameScreenReadiness.Wait("tv", () => [Screen("A")], _ => Bounds,
            _ => writes++, ms => elapsed += ms));
        Assert.Equal(2, writes);
        Assert.Equal(5000, elapsed);
    }

    [Fact]
    public void Legacy_numbers_are_pinned_to_devices_before_a_swap_without_mutating_the_settings()
    {
        var original = new AppConfig
        {
            FocusMonitor = "A", HideMonitors = ["B"], MonitorModes = new() { ["A"] = new() { Frequency = 120 } }
        };
        var before = DesktopSnapshot.Capture([Screen("A"), Screen("B", true, "desk")])!;
        var stable = before.PinIdentities(original);
        var next = DesktopSnapshot.Resolve(stable, [Screen("B", true), Screen("A", false, "desk")]);
        Assert.Equal("tv", stable.FocusMonitor);
        Assert.Equal("B", next.FocusMonitor);
        Assert.Equal(120, next.MonitorModes["B"].Frequency);
        Assert.Equal(["A"], next.HideMonitors);
        Assert.Equal("A", original.FocusMonitor);
        Assert.Equal(["B"], original.HideMonitors);
    }

    [Fact]
    public void Cached_active_tv_and_edid_resolution_without_current_mode_do_not_allow_launch()
    {
        var tv = new MonitorInfo { IsActive = true, IsPrimary = true, Width = 3840, Height = 2160 };
        Assert.False(GameScreenReadiness.IsReady(tv, null, null, new() { Width = 3840, Height = 2160 }));
    }

    [Fact]
    public void Target_must_have_a_real_desktop_surface_and_be_primary()
    {
        var tv = new MonitorInfo { IsActive = true, IsPrimary = true };
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, null));
        Assert.True(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
        tv.IsPrimary = false;
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
        tv.IsPrimary = true;
        tv.IsActive = false;
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
    }
}
