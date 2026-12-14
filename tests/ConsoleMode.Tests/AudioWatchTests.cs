using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class AudioWatchTests
{
    private static readonly AudioEndpoint Desk = new("desk", "Desk", "USB", true);
    private static readonly AudioEndpoint Tv = new("hdmi", "TV QLED", "GPU", true);
    private static readonly AudioEndpoint Bar = new("bar", "Receiver", "ARC", true);
    private static string Id(AudioEndpoint output) => AudioNaming.FriendlyId(output.AdapterName, output.Name);
    private static AudioInventory Inventory(params AudioEndpoint[] devices) => new(AudioDefaults.All(Desk.Id), devices);
    private static AudioWatch Auto(params AudioEndpoint[] before) =>
        AudioWatch.Create(Inventory(before), true, null, null, Tv.Name, 0)!;

    [Fact]
    public void No_change_or_failed_initial_read_needs_no_background_enumeration()
    {
        Assert.Null(AudioWatch.Create(Inventory(Desk), false, " ", null, null, 0));
        Assert.Null(AudioWatch.Create(null, false, Id(Tv), null, null, 0));
        Assert.Null(AudioWatch.Create(null, true, null, null, null, 0));
    }

    [Fact]
    public void An_output_arriving_during_wake_is_detected_on_the_first_poll()
    {
        var watch = Auto(Desk, Tv with { IsActive = false });
        var result = watch.Poll(0, () => Inventory(Desk, Tv), id => id == Tv.Id);
        Assert.Equal(Id(Tv), result!.FriendlyId);
        Assert.True(watch.Complete);
        Assert.Null(watch.Poll(99999, () => throw new Exception(), _ => throw new Exception()));
    }

    [Fact]
    public void Reconnected_outputs_use_the_current_endpoint_even_when_the_friendly_name_is_unchanged()
    {
        var watch = AudioWatch.Create(Inventory(Desk, Tv), false, Id(Tv), null, null, 0)!;
        var replacement = Tv with { Id = "new-hdmi" };
        var chosen = watch.Poll(0, () => Inventory(Desk, replacement), endpoint => endpoint == replacement.Id);
        Assert.Equal(Id(Tv), chosen!.FriendlyId);
    }

    [Theory]
    [InlineData("Wireless Controller")]
    [InlineData("DualSense Wireless Controller")]
    [InlineData("DUALSHOCK 4")]
    [InlineData("Xbox Controller")]
    [InlineData("Xbox Wireless Controller")]
    [InlineData("Xbox One Controller")]
    public void A_controller_arriving_before_the_tv_is_skipped_only_in_tv_auto_mode(string adapter)
    {
        var controller = new AudioEndpoint("pad", "Speakers", adapter, true);
        var watch = Auto(Desk);
        Assert.Null(watch.Poll(0, () => Inventory(Desk, controller), _ => throw new Exception()));
        Assert.False(watch.Complete);
        var selected = watch.Poll(3000, () => Inventory(Desk, controller, Tv), id => id == Tv.Id);
        Assert.Equal(Id(Tv), selected!.FriendlyId);

        var manual = AudioWatch.Create(Inventory(Desk), false, Id(controller), null, null, 0)!;
        var explicitChoice = manual.Poll(0, () => Inventory(Desk, controller), id => id == controller.Id);
        Assert.Equal(Id(controller), explicitChoice!.FriendlyId);
    }

    [Fact]
    public void A_new_gamepad_does_not_win_over_an_already_connected_tv_at_the_fallback_deadline()
    {
        var controller = new AudioEndpoint("pad", "Wireless Controller", "USB Audio", true);
        var watch = Auto(Desk, Tv);
        var result = watch.Poll(10000, () => Inventory(Desk, Tv, controller), id => id == Tv.Id);
        Assert.Equal(Id(Tv), result!.FriendlyId);
    }

    [Fact]
    public void The_auto_choice_does_not_change_other_roles_if_the_new_device_is_already_default()
    {
        var watch = Auto(Desk);
        var now = new AudioInventory(AudioDefaults.All(Tv.Id), [Desk, Tv]);
        Assert.Equal(Id(Tv), watch.Poll(0, () => now, _ => throw new Exception())!.FriendlyId);
    }

    [Fact]
    public void A_late_receiver_has_priority_over_an_already_active_screen()
    {
        var watch = Auto(Desk, Tv);
        Assert.Null(watch.Poll(9000, () => Inventory(Desk, Tv), _ => throw new Exception()));
        Assert.Equal(Id(Bar), watch.Poll(12000, () => Inventory(Tv, Desk, Bar), _ => true)!.FriendlyId);
    }

    [Fact]
    public void A_preexisting_tv_is_eligible_after_ten_seconds_without_a_launcher()
    {
        var watch = Auto(Desk, Tv);
        Assert.Null(watch.Poll(7000, () => Inventory(Desk, Tv), _ => throw new Exception()));
        Assert.Equal(Id(Tv), watch.Poll(10000, () => Inventory(Desk, Tv), _ => true)!.FriendlyId);
    }

    [Fact]
    public void A_preexisting_unrelated_device_never_becomes_an_automatic_fallback()
    {
        var watch = Auto(Desk, Bar);
        Assert.Null(watch.Poll(60000, () => Inventory(Desk, Bar), _ => throw new Exception()));
    }

    [Theory]
    [InlineData("Receiver", "bar")]
    [InlineData(null, "hdmi")]
    public void Multiple_new_outputs_use_the_hint_and_the_game_screen(string? hint, string expected)
    {
        var watch = AudioWatch.Create(Inventory(Desk), true, null, hint, Tv.Name, 0)!;
        var chosen = watch.Poll(0, () => Inventory(Desk, Tv, Bar), _ => true);
        Assert.Equal(Id(expected == "bar" ? Bar : Tv), chosen!.FriendlyId);
    }

    [Fact]
    public void A_fixed_target_ignores_other_arrivals_and_waits_until_active()
    {
        var watch = AudioWatch.Create(Inventory(Desk), false, Id(Tv).ToUpperInvariant(), null, null, 0)!;
        Assert.Null(watch.Poll(0, () => Inventory(Desk, Tv with { IsActive = false }, Bar), _ => throw new Exception()));
        Assert.Null(watch.Poll(2999, () => throw new Exception(), _ => throw new Exception()));
        Assert.Equal(Id(Tv), watch.Poll(3000, () => Inventory(Tv), _ => true)!.FriendlyId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_switches_back_off_and_still_retry_without_marking_the_target_selected(bool auto)
    {
        var watch = AudioWatch.Create(Inventory(Desk), auto, Id(Tv), null, null, 0)!;
        var after = Inventory(Desk, Tv);
        Assert.Null(watch.Poll(0, () => null, _ => throw new Exception()));
        for (var now = 3000; now <= 9000; now += 3000)
            Assert.Null(watch.Poll(now, () => after, _ => false));
        Assert.False(watch.Complete);
        Assert.Null(watch.Poll(38999, () => throw new Exception(), _ => throw new Exception()));
        Assert.Equal(Id(Tv), watch.Poll(39000, () => after, _ => true)!.FriendlyId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_missing_target_has_a_bounded_poll_rate_across_the_session(bool auto)
    {
        var inventory = Inventory(Desk);
        var watch = AudioWatch.Create(inventory, auto, Id(Tv), null, null, 0)!;
        var reads = 0;
        for (var ms = 0; ms < 60000; ms += 4000)
            watch.Poll(ms, () => { reads++; return inventory; }, _ => throw new Exception());
        Assert.Equal(9, reads);
        for (var ms = 60000; ms < 120000; ms += 4000)
            watch.Poll(ms, () => { reads++; return inventory; }, _ => throw new Exception());
        Assert.Equal(17, reads);
    }

    [Fact]
    public void Offline_saved_names_do_not_collect_translated_status_suffixes()
    {
        Assert.Equal("TV QLED (GPU)", AudioNaming.SavedName([], Id(Tv), "TV QLED (GPU) [Disabled]"));
        Assert.Equal("TV QLED (GPU)", AudioNaming.SavedName(Inventory(Tv).Devices, Id(Tv).ToLowerInvariant(), "old"));
        Assert.Equal("Original", AudioNaming.SavedName([], "unknown", "Original"));
        Assert.Equal("unknown", AudioNaming.SavedName([], "unknown", null));
        Assert.Equal("", AudioNaming.SavedName([], "", "previous"));
    }
}
