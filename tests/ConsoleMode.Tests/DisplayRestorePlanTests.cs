using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class DisplayRestorePlanTests
{
    private static readonly LayoutEntry Desk = new("A", "desk", "123", 32, 3840, 2160, 120, 0, 0);
    private static readonly LayoutEntry Tv = new("B", "tv", "456", 0, 0, 0, 0, 0, 0);

    private static Dictionary<string, Dictionary<string, string>> Backup(params LayoutEntry[] entries) =>
        DisplayIdentity.ParseLayout(DisplayIdentity.FormatLayout(entries).Split("\r\n"));

    private static MonitorInfo Screen(string name, string id, bool primary = false, bool active = true,
        int hz = 120, int width = 3840, int rotation = 0, int x = 0) => new()
    {
        Name = name, MonitorId = id, IsPrimary = primary, IsActive = active,
        ActiveLayout = active ? Desk with
        {
            Name = name, MonitorId = id, Width = width, Frequency = hz, Orientation = rotation, PositionX = x
        } : null
    };

    private static DisplayRestorePlan Restore(params MonitorInfo[] screens) =>
        DisplayRestorePlan.Create(Backup(Desk, Tv), new MonitorRestoreContext
        {
            OriginalPrimary = "A", FocusMonitor = "B", FocusWasInactive = true,
            HideStrategy = "turnOff", HideMonitors = ["A"]
        }, screens);

    [Fact]
    public void The_global_extend_fallback_cannot_wake_a_spare_or_a_previously_inactive_tv()
    {
        var desk = Screen("A", "desk", active: false);
        var tv = Screen("B", "tv", true);
        Assert.True(Restore(desk, tv).CanExtendAll);
        Assert.False(Restore(desk, tv, Screen("C", "spare", active: false)).CanExtendAll);
        Assert.False(Restore(desk, Screen("B", "tv", active: false), Screen("C", "spare", true)).CanExtendAll);
        Assert.False(Restore(Screen("A", "desk", true), tv).CanExtendAll);
        Assert.False(Restore(Screen("A", "unrelated", active: false), tv).CanExtendAll);
    }

    [Fact]
    public void All_offline_desktop_displays_may_use_the_fallback_only_if_both_are_identified()
    {
        var backup = Backup(Desk, Desk with { Name = "C", MonitorId = "second" });
        var desk = Screen("D", "desk", active: false);
        var second = Screen("A", "second", active: false);
        var tv = Screen("B", "tv", true);
        var context = new MonitorRestoreContext { OriginalPrimary = "A" };
        Assert.True(DisplayRestorePlan.Create(backup, context, [desk, second, tv]).CanExtendAll);
        Assert.False(DisplayRestorePlan.Create(backup, context, [desk, tv]).CanExtendAll);
        Assert.False(DisplayRestorePlan.Create(backup, context, [desk, second, tv, Screen("A", "clone")]).CanExtendAll);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_confirmed_layout_needs_no_sleep(bool positionsOnly)
    {
        var current = Restore(Screen("D", "desk", true));
        var result = DisplayRestorePlan.AfterChange(() => current, _ => Assert.Fail("Unnecessary delay"), positionsOnly);
        Assert.Same(current, result);
        Assert.True(result.Complete);
    }

    [Fact]
    public void A_mode_change_can_temporarily_remove_the_display_and_renumber_it()
    {
        var waited = 0;
        var result = DisplayRestorePlan.AfterChange(() => waited switch
        {
            < 200 => Restore(Screen("A", "desk", true, hz: 60)),
            < 1200 => Restore(Screen("A", "other", true)),
            _ => Restore(Screen("D", "desk", true))
        }, ms => waited += ms);
        Assert.Equal(1200, waited);
        Assert.Equal("D", result.Primary);
        Assert.True(result.Complete);
    }

    [Theory]
    [InlineData(false, false, 800)]
    [InlineData(true, false, 600)]
    [InlineData(false, true, 3300)]
    [InlineData(true, true, 600)]
    public void Unconfirmed_changes_have_a_bounded_wait(bool positionsOnly, bool missing, int expected)
    {
        var waited = 0;
        var state = missing ? Restore() : Restore(Screen("A", "desk", true, x: -300));
        var result = DisplayRestorePlan.AfterChange(() => state, ms => waited += ms, positionsOnly);
        Assert.Equal(expected, waited);
        Assert.False(result.Complete);
    }

    [Fact]
    public void Recheck_after_a_swap_before_detaching_the_tv()
    {
        var before = Restore(Screen("A", "desk", active: false), Screen("B", "tv", true));
        Assert.False(before.CanDetach);
        Assert.Equal(["A"], before.Enable);
        var swapped = Restore(Screen("A", "tv", true), Screen("B", "desk"));
        Assert.Equal("B", swapped.Primary);
        Assert.Equal(["B"], swapped.PowerOn);
        Assert.True(swapped.Ready);
        Assert.False(swapped.CanDetach);
        var primaryBack = Restore(Screen("A", "tv"), Screen("B", "desk", true));
        Assert.True(primaryBack.CanDetach);
        Assert.Equal(["A"], primaryBack.Disable);
        Assert.False(primaryBack.Complete);
        Assert.True(Restore(Screen("A", "tv", active: false), Screen("B", "desk", true)).Complete);
    }

    [Fact]
    public void A_missing_tv_never_takes_over_a_desktop_screen_or_detaches_an_unrelated_screen()
    {
        var desk = Restore(Screen("B", "desk", true));
        Assert.True(desk.Complete);
        Assert.Equal("desk", desk.Active["B"]["MonitorID"]);
        Assert.Empty(desk.Disable);
        var replacement = Restore(Screen("A", "desk", true), Screen("B", "other"));
        Assert.True(replacement.Complete);
        Assert.Empty(replacement.Disable);
    }

    [Fact]
    public void An_unavailable_original_screen_is_never_replaced_by_a_new_device_with_its_name()
    {
        var plan = Restore(Screen("A", "other", true), Screen("B", "tv"));
        Assert.Equal(["A"], plan.Missing);
        Assert.False(plan.Ready);
        Assert.False(plan.CanDetach);
        Assert.False(plan.Complete);
        Assert.Empty(plan.Active);
        Assert.Empty(plan.PowerOn);
    }

    [Fact]
    public void Ambiguous_identity_or_cloned_source_never_allows_detach()
    {
        Assert.False(Restore(Screen("A", "desk", true), Screen("B", "tv"), Screen("C", "desk")).Ready);
        Assert.False(Restore(Screen("A", "desk", true), Screen("B", "tv"), Screen("B", "other")).Ready);
        Assert.Null(DesktopSnapshot.Capture([Screen("A", "desk", true), Screen("A", "tv")]));
        Assert.Null(DesktopSnapshot.Capture([Screen("A", "desk", true), Screen("B", "tv", true)]));
    }

    [Theory]
    [InlineData(120, 3840, 0, 0, true, true)]
    [InlineData(119, 3840, 0, 0, true, true)]
    [InlineData(60, 3840, 0, 0, false, true)]
    [InlineData(120, 1920, 0, 0, false, true)]
    [InlineData(120, 3840, 2, 0, false, true)]
    [InlineData(120, 3840, 0, -1920, true, false)]
    public void Restore_checks_resolution_refresh_orientation_and_position(int hz, int width, int rotation, int x,
        bool correctMode, bool correctPosition)
    {
        var plan = Restore(Screen("A", "desk", true, hz: hz, width: width, rotation: rotation, x: x));
        Assert.Equal(correctMode, plan.WrongModes.Count == 0);
        Assert.Equal(correctPosition, plan.Misplaced.Count == 0);
        Assert.Equal(correctMode && correctPosition, plan.Complete);
    }

    [Fact]
    public void Missing_registry_ids_follow_device_paths_across_hdmi_renumbering()
    {
        static MonitorInfo NoDriverKey(string name, string path, bool active = true, bool primary = false) => new()
        {
            Name = name, DevicePath = path, IsActive = active, IsPrimary = primary,
            ActiveLayout = active ? Desk with { Name = name, MonitorId = "" } : null
        };
        var before = DesktopSnapshot.Capture([
            NoDriverKey("A", "deskPath", primary: true), NoDriverKey("B", "tvPath", active: false)
        ])!;
        var saved = Backup([.. before.Entries]);
        var context = new MonitorRestoreContext { OriginalPrimary = "A" };
        var swapped = DisplayRestorePlan.Create(saved, context, [
            NoDriverKey("A", "tvPath"), NoDriverKey("B", "DESKPATH", primary: true)
        ]);
        Assert.Equal("B", swapped.Primary);
        Assert.Equal(["A"], swapped.Disable);
        Assert.True(swapped.CanDetach);

        var replacement = DisplayRestorePlan.Create(saved, context, [
            NoDriverKey("A", "deskPath", primary: true), NoDriverKey("B", "sparePath")
        ]);
        Assert.True(replacement.Complete);
        Assert.Empty(replacement.Disable);
        var absent = DisplayRestorePlan.Create(saved, context, [
            NoDriverKey("A", "otherPath", primary: true), NoDriverKey("B", "tvPath")
        ]);
        Assert.False(absent.CanDetach);
        Assert.False(absent.Complete);
        Assert.Equal(["A"], absent.Missing);
    }

    [Theory]
    [InlineData("[Monitor0]|Name=B|Width=0|Height=0")]
    [InlineData("[Monitor1]|Name=a|Width=0|Height=0")]
    [InlineData("[Monitor1]|Width=0|Height=0")]
    [InlineData("[Monitor1]")]
    [InlineData("[Monitor]")]
    [InlineData("[Monitor1]garbage")]
    [InlineData("WIDTH=0|Height=0")]
    [InlineData("Name=B")]
    [InlineData("DisplayFrequency=oops")]
    [InlineData("PositionX=1024")]
    [InlineData("PositionX=0|PositionY=bad")]
    [InlineData("BitsPerPixel=-1")]
    public void Corrupt_or_ambiguous_backup_is_never_used_for_partial_restore(string suffix)
    {
        var saved = DisplayIdentity.ParseLayout(("[Monitor0]|Name=A|Width=3840|Height=2160|" + suffix).Split('|'));
        var plan = DisplayRestorePlan.Create(saved, new(), [Screen("A", "desk", true), Screen("B", "tv")]);
        Assert.False(plan.Ready);
        Assert.False(plan.Complete);
        Assert.Empty(plan.Active);
        Assert.Empty(plan.Disable);
    }

    [Fact]
    public void Old_backups_without_rotation_or_identity_still_work_by_name()
    {
        var saved = DisplayIdentity.ParseLayout(["[Monitor0]", "Name=A", "Width=3840", "Height=2160"]);
        var screen = Screen("A", "desk", true, rotation: 2);
        Assert.True(DisplayRestorePlan.Create(saved, new(), [screen]).Complete);
        saved["A"]["DisplayOrientation"] = "9";
        Assert.False(DisplayRestorePlan.Create(saved, new(), [screen]).Ready);
    }

    [Fact]
    public void A_wake_that_swaps_the_primary_display_preserves_the_original_restore_targets()
    {
        var saved = new AppConfig
        {
            FocusMonitor = "tv", HideMonitors = ["desk"], HideStrategy = "turnOff"
        };
        var desktop = DesktopSnapshot.Capture([Screen("A", "desk", true)])!;
        var meta = desktop.Metadata(DesktopSnapshot.Resolve(saved, desktop.Screens));
        Assert.True(meta.FocusWasInactive);
        Assert.Equal("tv", meta.FocusMonitor);
        Assert.Equal("A", meta.OriginalPrimary);
        Assert.Equal(["A"], meta.HideMonitors);

        var context = new MonitorRestoreContext
        {
            FocusMonitor = meta.FocusMonitor, FocusWasInactive = meta.FocusWasInactive, OriginalPrimary = meta.OriginalPrimary,
            HideMonitors = meta.HideMonitors, HideStrategy = meta.HideStrategy!
        };
        var backup = Backup([.. desktop.Entries]);
        MonitorInfo[] awake = [Screen("A", "tv", true), Screen("B", "desk")];
        var resolved = DesktopSnapshot.Resolve(saved, awake);
        Assert.Equal("A", resolved.FocusMonitor);
        Assert.Equal(["B"], resolved.HideMonitors);
        var plan = DisplayRestorePlan.Create(backup, context, awake);
        Assert.Equal("B", plan.Primary);
        Assert.Equal(["B"], plan.PowerOn);
        Assert.False(plan.CanDetach);
        Assert.Equal(["A"], plan.Disable);
        Assert.True(DisplayRestorePlan.Create(backup, context, [Screen("B", "desk", true), Screen("A", "tv")]).CanDetach);
        Assert.True(DisplayRestorePlan.Create(backup, context, [Screen("B", "desk", true)]).Complete);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_tv_already_listed_before_wake_keeps_its_original_activity(bool active)
    {
        var saved = new AppConfig { FocusMonitor = "tv" };
        var desktop = DesktopSnapshot.Capture([Screen("A", "desk", true), Screen("B", "tv", active: active)])!;
        var meta = desktop.Metadata(DesktopSnapshot.Resolve(saved, desktop.Screens));
        Assert.Equal("B", meta.FocusMonitor);
        Assert.Equal(!active, meta.FocusWasInactive);
        var plan = DisplayRestorePlan.Create(Backup([.. desktop.Entries]),
            new() { FocusMonitor = meta.FocusMonitor, FocusWasInactive = meta.FocusWasInactive, OriginalPrimary = meta.OriginalPrimary },
            [Screen("B", "desk", true), Screen("A", "tv")]);
        Assert.Equal(!active, plan.CanDetach);
        Assert.Equal(active, plan.Complete);
    }

    [Fact]
    public void A_duplicate_device_id_blocks_capture_and_late_tv_detachment()
    {
        MonitorInfo[] screens = [Screen("A", "desk", true), Screen("B", "tv"), Screen("C", "TV")];
        Assert.Null(DesktopSnapshot.Capture(screens));
        var plan = DisplayRestorePlan.Create(Backup(Desk), new() { FocusWasInactive = true, FocusMonitor = "tv" }, screens);
        Assert.False(plan.Complete);
        Assert.False(plan.CanDetach);
        Assert.Equal(["tv"], plan.Missing);
    }

    [Fact]
    public void A_tv_absent_at_backup_time_can_only_be_detached_by_its_id()
    {
        var context = new MonitorRestoreContext { FocusWasInactive = true, FocusMonitor = "tv" };
        MonitorInfo[] screens = [Screen("B", "tv"), Screen("A", "desk", true)];
        Assert.Equal(["B"], DisplayRestorePlan.Create(Backup(Desk), context, screens).Disable);
        context.FocusMonitor = "B";
        Assert.Empty(DisplayRestorePlan.Create(Backup(Desk), context, screens).Disable);
    }
}
