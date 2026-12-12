using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class DesktopSnapshotTests
{
    private static MonitorInfo Screen(string name, string id, bool primary = false, bool active = true) => new()
    {
        Name = name, MonitorId = id, IsPrimary = primary, IsActive = active,
        Width = 3840, Height = 2160,
        ActiveLayout = active ? new LayoutEntry(name, id, "", 32, 3840, 2160, 120, primary ? 0 : -3840, 0, 2) : null
    };

    [Fact]
    public void Snapshot_keeps_primary_orientation_and_negative_offsets_and_ignores_offline_edid_size()
    {
        var desktop = DesktopSnapshot.Capture([
            Screen("D1", "desk", true), Screen("D2", "side"), Screen("D3", "tv", active: false)
        ])!;
        Assert.Equal("D1", desktop.Primary);
        Assert.Equal(2, desktop.Entries[1].Orientation);
        Assert.Equal(-3840, desktop.Entries[1].PositionX);
        Assert.Equal(120, desktop.Entries[1].Frequency);
        Assert.Equal(0, desktop.Entries[2].Width);
        Assert.Equal(0, desktop.Entries[2].Height);
    }

    [Fact]
    public void A_transient_missing_primary_or_missing_active_mode_is_not_a_usable_backup()
    {
        Assert.Null(DesktopSnapshot.Capture([]));
        Assert.Null(DesktopSnapshot.Capture([Screen("D1", "desk")]));
        Assert.Null(DesktopSnapshot.Capture([Screen("D1", "desk", true, false)]));
        var unknown = new MonitorInfo { Name = "D2", Width = 3840, Height = 2160, IsActive = true };
        Assert.Null(DesktopSnapshot.Capture([Screen("D1", "desk", true), unknown]));
    }

    [Fact]
    public void A_renamed_desk_screen_is_followed_even_when_the_game_screen_keeps_its_name()
    {
        var saved = new AppConfig
        {
            FocusMonitor = "tv", HideMonitors = ["desk", "D2", "tv", "missing"],
            MonitorModes = new() { ["tv"] = new() { Frequency = 120 } }
        };
        var first = DesktopSnapshot.Resolve(saved, [Screen("D1", "tv", true), Screen("D2", "desk")]);
        var next = DesktopSnapshot.Resolve(saved, [Screen("D1", "tv", true), Screen("D3", "desk")]);
        Assert.Equal("D1", first.FocusMonitor);
        Assert.Equal("D1", next.FocusMonitor);
        Assert.Equal(["D2", "missing"], first.HideMonitors);
        Assert.Equal(["D3", "D2", "missing"], next.HideMonitors);
        Assert.Equal(120, next.MonitorModes["d1"].Frequency);
        Assert.Equal("tv", saved.FocusMonitor);
    }

    [Theory]
    [InlineData(120, true, true)]
    [InlineData(0, true, true)]
    [InlineData(119, true, false)]
    [InlineData(120, false, false)]
    public void Only_an_exact_primary_mode_can_skip_the_switch(int hz, bool primary, bool skip)
    {
        var request = new SavedDisplayMode { Width = 3840, Height = 2160, Frequency = hz };
        Assert.Equal(skip, DesktopSnapshot.AlreadyApplied(Screen("D1", "tv", primary), request));
        request.Width = 2560;
        Assert.False(DesktopSnapshot.AlreadyApplied(Screen("D1", "tv", primary), request));
        Assert.False(DesktopSnapshot.AlreadyApplied(null, request));
    }

    [Theory]
    [InlineData("0", "0", true)]
    [InlineData("1920", "1080", true)]
    [InlineData("1920", "0", false)]
    [InlineData("", "0", false)]
    [InlineData("-1", "0", false)]
    [InlineData("0", "bad", false)]
    public void Mixed_or_unreadable_sizes_never_mean_detach(string width, string height, bool usable)
    {
        var specs = DisplayIdentity.ParseLayout([
            "[Monitor0]", "Name=DESK", "Width=1920", "Height=1080",
            "[Monitor1]", "Name=TV", "Width=" + width, "Height=" + height]);
        Assert.Equal(usable, DesktopSnapshot.CanRestore(specs));
    }

    [Fact]
    public void A_backup_without_any_active_monitor_cannot_be_restored()
    {
        Assert.False(DesktopSnapshot.CanRestore(DisplayIdentity.ParseLayout([])));
        Assert.False(DesktopSnapshot.CanRestore(DisplayIdentity.ParseLayout(["[Monitor0]", "Name=TV", "Width=0", "Height=0"])));
    }
}
