using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameDisplayModeTests
{
    private static SavedDisplayMode UHD(int hz = 120) => new() { Width = 3840, Height = 2160, Frequency = hz };
    private static MonitorInfo Screen(int hz = 60, string name = "A", string id = "tv", bool active = true, string path = "path") => new()
    {
        Name = name, MonitorId = id, IsActive = active, DevicePath = path,
        ActiveLayout = active ? new LayoutEntry(name, id, "", 32, 3840, 2160, hz, 0, 0) : null
    };

    [Fact]
    public void Quick_probe_and_picker_require_the_same_active_screen()
    {
        var probes = 0;
        bool Probe(string name) { Assert.Equal("A", name); probes++; return true; }
        Assert.True(GameDisplayMode.HasOptions("tv", () => [Screen()], Probe));
        Assert.False(GameDisplayMode.HasOptions("tv", () => [Screen(active: false)], Probe));
        Assert.False(GameDisplayMode.HasOptions("tv", () => [Screen(), Screen(id: "desk")], Probe));
        Assert.False(GameDisplayMode.HasOptions("tv", () => [], Probe));
        Assert.Equal(1, probes);
        Assert.False(GameDisplayMode.HasOptions("tv", () => [Screen()], _ => false));
    }

    [Fact]
    public void Quick_probe_discards_disconnected_renumbered_and_replaced_targets()
    {
        foreach (var after in new MonitorInfo[][] { [], [Screen(name: "B")], [Screen(id: "desk")],
                     [Screen(path: "other")], [Screen(active: false)], [Screen(), Screen(id: "desk")] })
        {
            var reads = 0;
            Assert.False(GameDisplayMode.HasOptions("tv", () => ++reads == 1 ? [Screen()] : after, _ => true));
            Assert.Equal(2, reads);
        }
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1920, 1080, 0)]
    [InlineData(1920, 0, 60)]
    [InlineData(0, 1080, 120)]
    [InlineData(3840, 2160, 119)]
    [InlineData(1920, 1080, 60)]
    public void Presence_matches_the_full_picker_even_when_DXGI_offers_extra_rates(int width, int height, int frequency)
    {
        var mode = new CachedDisplayMode(width, height, frequency);
        var precise = new DriverTiming(3840, 2160, new DisplayRate(120000, 1001));
        Assert.Equal(DisplayTimings.Merge([mode], [precise]).Length > 0, DisplayTimings.Usable(mode));
        Assert.Equal(DisplayTimings.Merge([mode], []).Length > 0, DisplayTimings.Usable(mode));
    }

    [Fact]
    public void Picker_uses_the_latest_mode_on_the_original_device()
    {
        var reads = 0;
        var options = GameDisplayMode.ReadOptions("tv", () => [Screen(++reads == 1 ? 60 : 120)], name =>
        {
            Assert.Equal("A", name);
            return new[] { 60, 120 };
        }, out var current);
        Assert.Equal(120, current!.Frequency);
        Assert.Equal([60, 120], options);
        Assert.Equal(2, reads);
    }

    [Fact]
    public void Inactive_or_cloned_targets_do_not_start_a_mode_scan()
    {
        foreach (var layout in new MonitorInfo[][] { [], [Screen(active: false)], [Screen(), Screen(id: "desk")] })
        {
            Assert.Empty(GameDisplayMode.ReadOptions<int>("tv", () => layout, _ => throw new Exception(), out var current));
            Assert.Null(current);
        }
    }

    [Fact]
    public void Results_from_renumbered_removed_or_replaced_screens_are_discarded()
    {
        foreach (var after in new MonitorInfo[][] { [], [Screen(name: "B")], [Screen(id: "desk")],
                     [Screen(path: "other")], [Screen(active: false)], [Screen(), Screen(id: "desk")] })
        {
            var reads = 0;
            Assert.Empty(GameDisplayMode.ReadOptions<int>("tv", () => ++reads == 1 ? [Screen()] : after,
                _ => [60, 120], out var current));
            Assert.Null(current);
            Assert.Equal(2, reads);
        }
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 0, 120)]
    [InlineData(3840, 0, 120)]
    [InlineData(0, 2160, 120)]
    [InlineData(3840, 2160, -1)]
    public void Invalid_modes_make_no_requests(int width, int height, int frequency)
    {
        var mode = new SavedDisplayMode { Width = width, Height = height, Frequency = frequency };
        Assert.Null(GameDisplayMode.Apply("tv", mode, () => throw new Exception(),
            (_, _) => throw new Exception(), _ => throw new Exception()));
    }

    [Theory]
    [InlineData(120, true)]
    [InlineData(119, true)]
    [InlineData(118, false)]
    [InlineData(60, false)]
    [InlineData(0, false)]
    public void The_actual_mode_is_required_before_confirmation_and_after_hdr(int hz, bool matches)
    {
        Assert.Equal(matches, GameDisplayMode.Matches(Screen(hz), UHD()));
        Assert.False(GameDisplayMode.Matches(Screen(hz, active: false), UHD()));
        Assert.False(GameDisplayMode.Matches(null, UHD()));
    }

    [Fact]
    public void A_matching_mode_needs_no_write_even_on_a_secondary_desktop_screen()
    {
        var screen = Screen(120);
        foreach (var request in new[] { UHD(), UHD(0), new SavedDisplayMode { Frequency = 120 } })
            Assert.Same(screen, GameDisplayMode.Apply("tv", request, () => [screen],
                (_, _) => throw new Exception(), _ => throw new Exception()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_rejection_aborts_without_retrying_or_applying_a_failed_test(bool rejectTest)
    {
        var calls = new List<bool>();
        Assert.Null(GameDisplayMode.Apply("tv", UHD(), () => [Screen()], (_, test) =>
        {
            calls.Add(test);
            return test == rejectTest ? -2 : 0;
        }, _ => throw new Exception()));
        Assert.Equal(rejectTest ? new[] { true } : [true, false], calls);
    }

    [Fact]
    public void A_success_code_is_not_confirmation_if_the_screen_stays_at_60_hz()
    {
        var elapsed = 0;
        var calls = new List<bool>();
        Assert.Null(GameDisplayMode.Apply("tv", UHD(), () => [Screen()],
            (_, test) => { calls.Add(test); return 0; }, ms => elapsed += ms));
        Assert.Equal([true, false, true, false, true, false], calls);
        Assert.Equal(2400, elapsed);
    }

    [Fact]
    public void A_driver_reporting_119_after_120_is_not_reapplied_after_a_brief_blackout()
    {
        var elapsed = 0;
        var calls = new List<bool>();
        var result = GameDisplayMode.Apply("tv", UHD(), () => elapsed switch
        {
            0 => [Screen(119)],
            200 => [],
            400 => [Screen(119, active: false)],
            _ => [Screen(119, "B")]
        }, (_, test) => { calls.Add(test); return 0; }, ms => elapsed += ms);
        Assert.Equal([true, false], calls);
        Assert.Equal(600, elapsed);
        Assert.Equal("B", result!.Name);
    }

    [Fact]
    public void A_display_renumbered_during_validation_is_tested_again_under_its_new_name()
    {
        var calls = new List<(string, bool)>();
        var result = GameDisplayMode.Apply("tv", UHD(),
            () => calls.Count == 0 ? [Screen()] : [Screen(120, id: "desk"), Screen(calls.Count == 3 ? 120 : 60, "B")],
            (name, test) => { calls.Add((name, test)); return 0; }, _ => { });
        Assert.Equal([("A", true), ("B", true), ("B", false)], calls);
        Assert.Equal("B", result!.Name);
    }

    [Theory]
    [InlineData("tv", "tv", "different path")]
    [InlineData("A", "other", "path")]
    public void A_reused_name_or_id_cannot_cross_the_gap_between_test_and_apply(string lookup, string id, string path)
    {
        var calls = new List<bool>();
        Assert.Null(GameDisplayMode.Apply(lookup, UHD(),
            () => calls.Count == 0 ? [Screen()] : [Screen(id: id, path: path)],
            (_, test) => { calls.Add(test); return 0; }, _ => { }));
        Assert.Equal([true], calls);
    }

    [Fact]
    public void A_target_replaced_while_the_screen_is_dark_cannot_confirm_the_previous_display()
    {
        var applied = false;
        Assert.Null(GameDisplayMode.Apply("tv", UHD(),
            () => applied ? [Screen(120, path: "other")] : [Screen()],
            (_, test) => { applied = !test; return 0; }, _ => { }));
    }

    [Fact]
    public void The_path_from_the_initial_snapshot_is_checked_before_the_first_test()
    {
        Assert.Null(GameDisplayMode.Apply("tv", UHD(), () => [Screen()],
            (_, _) => throw new Exception(), _ => throw new Exception(), expectedPath: "previous"));
    }

    [Fact]
    public void A_replacement_or_ambiguous_screen_never_receives_the_change()
    {
        MonitorInfo[][] scenarios =
        [
            [], [Screen(id: "desk")], [Screen(active: false)], [Screen(), Screen(name: "B")],
            [Screen(), Screen(id: "desk")], [new() { Name = "A", MonitorId = "tv", IsActive = true }]
        ];
        foreach (var screens in scenarios)
            Assert.Null(GameDisplayMode.Apply("tv", UHD(), () => screens, (_, _) => throw new Exception(), _ => { }));
    }
}
