using ConsoleMode.Services;
using static ConsoleMode.Services.ControllerShortcuts;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public sealed class ShortcutHoldsTests
{
    private static readonly TimeSpan Long = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan Quick = TimeSpan.FromMilliseconds(250);
    private const ushort Chord = Back | Y;
    private static ShortcutHolds Create(ushort mask = Chord)
    {
        var holds = new ShortcutHolds();
        holds.Configure(ShortcutSlot.Menu, mask, Quick);
        return holds;
    }

    private static bool Sample(ShortcutHolds state, long now, ushort first, ushort second = 0)
    {
        state.BeginSample(i => i == 0 ? first : i == 1 ? second : null);
        return state.Fired(ShortcutSlot.Menu, now);
    }

    [Fact]
    public void A_disabled_or_invalid_shortcut_needs_no_readers()
    {
        var state = Create(A);
        Assert.False(state.Enabled);
        Assert.False(state.NeedsHomeReader);
        state.BeginSample(_ => throw new Exception());
        Assert.False(state.Fired(ShortcutSlot.Menu, 1000));
    }

    [Fact]
    public void Switching_shortcuts_does_not_restart_the_others()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 100, Chord));
        state.Configure(ShortcutSlot.TaskView, Guide, Long);
        state.Configure(ShortcutSlot.Menu, Chord, Quick);
        Assert.True(state.NeedsHomeReader);
        Assert.True(Sample(state, 350, Chord));
        state.Configure(ShortcutSlot.TaskView, 0, Long);
        Assert.False(state.NeedsHomeReader);
        Assert.True(state.Enabled);
        state.Configure(ShortcutSlot.Menu, 0, Quick);
        Assert.False(state.Enabled);
    }

    [Fact]
    public void Only_guide_alone_can_be_reported_by_the_other_home_button_reader()
    {
        var state = Create(Guide | Y);
        Assert.True(state.Enabled);
        Assert.False(state.NeedsHomeReader);
        state.Configure(ShortcutSlot.Menu, Guide, Quick);
        Assert.True(state.NeedsHomeReader);
    }

    [Fact]
    public void A_hold_requires_release_on_start_resume_or_reconfiguration_and_fires_once()
    {
        var state = Create();
        Assert.False(Sample(state, 0, Chord));
        Assert.False(Sample(state, 1000, Chord));
        Assert.False(Sample(state, 1100, 0));
        Assert.False(Sample(state, 1200, Chord));
        Assert.False(Sample(state, 1449, Chord));
        Assert.True(Sample(state, 1450, Chord));
        Assert.False(Sample(state, 5000, Chord));
        state.Configure(ShortcutSlot.Menu, 0, Quick);
        state.Configure(ShortcutSlot.Menu, Chord, Quick);
        Assert.False(Sample(state, 6000, Chord));
        Assert.False(Sample(state, 7000, Chord));
        state.Configure(ShortcutSlot.Menu, Guide, TimeSpan.Zero);
        Assert.False(Sample(state, 7100, Guide));
        Assert.False(Sample(state, 7200, 0));
        Assert.True(Sample(state, 7300, Guide));
        Assert.False(Sample(state, 7400, Guide));
    }

    [Fact]
    public void Two_pads_cannot_complete_each_others_chord_or_hold_time()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 100, Back, Y));
        Assert.False(Sample(state, 500, Back, Y));
        Assert.False(Sample(state, 600, Chord));
        Assert.False(Sample(state, 900, 0, Chord));
        Assert.False(Sample(state, 1149, 0, Chord));
        Assert.True(Sample(state, 1150, 0, Chord));
        Assert.False(Sample(state, 2000, Chord));
    }

    [Fact]
    public void A_second_pad_does_not_interrupt_the_original_one()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 100, 0, Chord));
        Assert.True(Sample(state, 350, Chord, Chord));
    }

    [Fact]
    public void Sony_devices_keep_their_own_identity_and_never_combine_with_XInput()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        var devices = new Dictionary<string, ushort> { ["pad1"] = Y, ["pad2"] = Back };
        bool Hid(long now)
        {
            state.BeginSample(i => i == 0 ? Back : null);
            state.AddHid(devices);
            return state.Fired(ShortcutSlot.Menu, now);
        }
        Assert.False(Hid(100));
        Assert.False(Hid(400));
        devices["pad1"] = Chord;
        Assert.False(Hid(500));
        devices.Remove("pad1");
        devices["pad2"] = Chord;
        Assert.False(Hid(800));
        Assert.True(Hid(1050));
    }

    [Fact]
    public void Reconnected_xinput_slot_with_guide_down_is_not_a_short_press()
    {
        var state = Create();
        state.Configure(ShortcutSlot.Menu, Guide, TimeSpan.Zero);
        Assert.False(Sample(state, 0, 0));
        state.BeginSample(_ => null);
        Assert.False(state.Fired(ShortcutSlot.Menu, 100));
        Assert.False(Sample(state, 200, Guide));
        Assert.False(Sample(state, 1500, Guide));
        Assert.False(Sample(state, 1600, 0));
        Assert.True(Sample(state, 1700, Guide));
    }

    [Fact]
    public void A_held_hid_chord_after_reconnect_requires_a_fresh_edge_on_that_pad()
    {
        var state = Create();
        bool Poll(long time, ushort? mask)
        {
            state.BeginSample(_ => null);
            if (mask is { } held) state.AddHid(new() { ["Sony1"] = held });
            return state.Fired(ShortcutSlot.Menu, time);
        }
        Assert.False(Poll(0, 0));
        Assert.False(Poll(100, Chord));
        Assert.False(Poll(300, null));
        Assert.False(Poll(400, Chord));
        Assert.False(Poll(700, Chord));
        Assert.False(Poll(900, Y));
        Assert.False(Poll(1000, Chord));
        Assert.True(Poll(1250, Chord));
    }

    [Fact]
    public void Reconnecting_a_second_pad_does_not_cancel_a_real_hold()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 100, Chord));
        state.BeginSample(i => i == 0 ? Chord : null);
        Assert.False(state.Fired(ShortcutSlot.Menu, 200));
        Assert.True(Sample(state, 350, Chord, Chord));
    }

    [Fact]
    public void A_hundred_ticks_with_four_active_shortcuts_read_each_slot_only_once_per_tick()
    {
        var state = Create();
        foreach (var slot in Slots) state.Configure(slot, Suggested(slot), Long);
        var reads = new int[4];
        for (var tick = 0; tick < 100; tick++)
        {
            state.BeginSample(i => { reads[i]++; return null; });
            foreach (var slot in Slots) Assert.False(state.Fired(slot, tick * 100));
        }
        Assert.Equal([100, 100, 100, 100], reads);
    }

    [Fact]
    public void Empty_xinput_slots_are_read_once_a_second_and_a_connected_pad_on_every_poll()
    {
        var slots = new XInputSlots();
        bool[] connected = [false, true, false, false];
        var reads = new int[4];
        void Poll(long now)
        {
            for (uint slot = 0; slot < 4; slot++)
            {
                if (!slots.IsDue(slot, now)) continue;
                reads[slot]++;
                slots.Record(slot, connected[slot], now);
            }
        }

        for (var tick = 0; tick < 100; tick++) Poll(tick * 20); // two seconds of Guide gesture polling
        Assert.Equal([2, 100, 2, 2], reads);

        // Another pad joins right after a check: found within a second, then read on every poll.
        Poll(2000);
        connected[0] = true;
        Array.Clear(reads);
        for (var now = 2020; now <= 3100; now += 20) Poll(now);
        Assert.Equal([6, 55, 1, 1], reads);

        // Unplugged: one read notices it. After a resume every slot is checked at once.
        connected[1] = false;
        Array.Clear(reads);
        Poll(3120);
        Poll(3140);
        Assert.Equal([2, 1, 0, 0], reads);
        slots.Reset();
        Poll(3160);
        Assert.Equal([3, 2, 1, 1], reads);
    }

    [Fact]
    public void Polling_after_warmup_allocates_no_device_snapshots()
    {
        var state = Create();
        var hid = new Dictionary<string, ushort> { ["a"] = Chord, ["b"] = Y };
        Func<uint, ushort?> read = i => i == 1 ? Guide : null;
        int Poll(int sample)
        {
            hid["a"] = sample % 5 == 0 ? (ushort)0 : Chord;
            state.BeginSample(read);
            state.AddHid(hid);
            var matches = 0;
            foreach (var slot in Slots)
                if (state.Fired(slot, sample * 100L)) matches++;
            return matches;
        }
        // Warm up release, tracking, completed hold and suppression paths.
        for (var i = 0; i < 1000; i++) Poll(i);
        var fired = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1000; i < 11_000; i++) fired += Poll(i);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(2000, fired);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Resume_invalidates_pending_hold_and_requires_a_new_press()
    {
        var state = Create();
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 100, Chord));
        state.Reset();
        Assert.False(Sample(state, 4000, Chord));
        Assert.False(Sample(state, 5000, Chord));
        Assert.False(Sample(state, 5100, 0));
        Assert.False(Sample(state, 5200, Chord));
        Assert.True(Sample(state, 5500, Chord));
    }

    [Theory]
    [InlineData(Back)]
    [InlineData(Y)]
    public void Menu_fires_once_per_complete_hold_after_either_press_order(ushort first)
    {
        var state = Create();
        state.Configure(ShortcutSlot.Menu, Chord, TimeSpan.FromSeconds(MenuHoldSeconds));
        Assert.False(Sample(state, 0, 0));
        Assert.False(Sample(state, 1, first));
        Assert.False(Sample(state, 1500, Chord));
        Assert.False(Sample(state, 2499, 0));
        Assert.False(Sample(state, 2600, Chord));
        Assert.False(Sample(state, 3599, Chord));
        Assert.True(Sample(state, 3600, Chord));
        Assert.False(Sample(state, 8000, Chord, Chord));
        Assert.False(Sample(state, 8100, first));
        Assert.False(Sample(state, 8200, Chord));
        Assert.False(Sample(state, 9300, Chord));
        Assert.False(Sample(state, 9400, 0));
        Assert.False(Sample(state, 9500, Chord));
        Assert.True(Sample(state, 10500, Chord));
    }

    [Fact]
    public void Two_overlapping_gestures_cannot_open_another_panel_or_exit_a_session()
    {
        var holds = Create();
        holds.Configure(ShortcutSlot.Exit, Start | Back, Long);
        holds.Configure(ShortcutSlot.TaskView, Back | X, Quick);
        foreach (var now in new[] { 0, 100, 400, 1500 })
        {
            holds.BeginSample(i => i == 0 ? (ushort)(now == 0 ? 0 : Chord | Start | X) : null);
            foreach (var slot in Slots) Assert.False(holds.Fired(slot, now));
        }
        Assert.False(Sample(holds, 1600, 0));
        Assert.False(Sample(holds, 1700, Chord | 1));
        Assert.True(Sample(holds, 1950, Chord | 1)); // A stick doesn't invalidate the chord.
    }

    [Fact]
    public void Hid_and_a_delayed_xinput_mirror_cannot_fire_twice()
    {
        var holds = Create();
        var hid = new Dictionary<string, ushort>();
        bool Feed(long time, ushort sony, ushort steam)
        {
            holds.BeginSample(i => i == 0 ? steam : null);
            hid["pad"] = sony;
            holds.AddHid(hid);
            return holds.Fired(ShortcutSlot.Menu, time);
        }
        Assert.False(Feed(0, 0, 0));
        Assert.False(Feed(100, Chord, Y));
        Assert.False(Feed(200, Chord, Chord));
        Assert.True(Feed(350, Chord, Chord));
        Assert.False(Feed(500, 0, Chord));
        Assert.False(Feed(1000, 0, Chord));
        Assert.False(Feed(1100, 0, 0));
        Assert.False(Feed(1200, Chord, Chord));
        Assert.True(Feed(1450, Chord, Chord));
    }
}
