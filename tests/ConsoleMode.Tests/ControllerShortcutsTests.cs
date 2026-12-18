using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public class ControllerShortcutsTests
{
    [Fact]
    public void Dictionary_sampling_is_allocation_free_and_keeps_devices_separate()
    {
        var devices = new Dictionary<string, ushort> { ["first"] = 0x20, ["second"] = 0x4000 };
        Assert.False(ControllerShortcuts.IsHeldOnAnyDevice(0x4020, devices));
        Assert.False(ControllerShortcuts.IsHeldOnAnyDevice(0, devices));
        devices["first"] = 0x4020;
        for (var i = 0; i < 100; i++) ControllerShortcuts.IsHeldOnAnyDevice(0x4020, devices);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var matches = 0;
        for (var i = 0; i < 10000; i++)
            if (ControllerShortcuts.IsHeldOnAnyDevice(0x4020, devices)) matches++;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(10000, matches);
        Assert.Equal(0L, allocated);
        devices.Remove("first");
        Assert.False(ControllerShortcuts.IsHeldOnAnyDevice(0x4020, devices));
    }

    private static ushort[] Masks(ushort home = 0, ushort menu = 0, ushort exit = 0, ushort taskView = 0) => [home, menu, exit, taskView];
    private static IReadOnlyDictionary<string, ushort> Devices(params (string Id, ushort Buttons)[] devices) =>
        devices.ToDictionary(device => device.Id, device => device.Buttons, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Legacy_json_has_no_menu_shortcut_or_onboarding_marker()
    {
        var config = JsonSerializer.Deserialize<AppConfig>("{}")!;
        Assert.Equal(0, config.HomeShortcut);
        Assert.Equal(0, config.MenuShortcut);
        Assert.Equal(0, config.ExitShortcut);
        Assert.False(config.ShortcutsOnboardingDone);
    }

    [Fact]
    public void An_old_config_with_the_home_button_on_still_starts_with_nothing_set()
    {
        var config = JsonSerializer.Deserialize<AppConfig>("""{"homeButtonLaunch":true}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(0, config.HomeShortcut);
        Assert.False(config.ShortcutsOnboardingDone);
    }

    [Theory]
    [InlineData(0, false, false, true)]
    [InlineData(0, true, false, false)]
    [InlineData(0, false, true, false)]
    [InlineData(0x8020, false, false, false)]
    [InlineData(0x4020, false, false, false)]
    public void Legacy_offer_respects_prior_decisions_custom_assignments_and_unreadable_profiles(
        int saved, bool offered, bool review, bool expected) =>
        Assert.Equal(expected, ControllerShortcuts.OfferMenu(saved, offered, review));

    [Fact]
    public void Suggested_shortcuts_are_valid_and_do_not_collide()
    {
        foreach (var slot in ControllerShortcuts.Slots)
        {
            var suggested = ControllerShortcuts.Suggested(slot);
            Assert.True(ControllerShortcuts.IsAcceptable(suggested), slot.ToString());
            Assert.Null(ControllerShortcuts.FindConflict(slot, suggested, Masks()));
        }
        var all = ControllerShortcuts.Slots.Select(ControllerShortcuts.Suggested).ToArray();
        foreach (var slot in ControllerShortcuts.Slots)
            Assert.Null(ControllerShortcuts.FindConflict(slot, all[(int)slot], all));
    }

    [Theory]
    [InlineData(ControllerShortcuts.Guide, true)]
    [InlineData(ControllerShortcuts.Back | ControllerShortcuts.Y, true)]
    [InlineData(ControllerShortcuts.Start | ControllerShortcuts.Back | ControllerShortcuts.A, true)]
    [InlineData(ControllerShortcuts.Guide | ControllerShortcuts.A, true)]
    [InlineData(ControllerShortcuts.A, false)]          // a lone face button fires in every game
    [InlineData(ControllerShortcuts.Start, false)]
    [InlineData(0, false)]
    [InlineData(0x0001 | 0x0002, false)]                 // D-pad: a Sony stick also sets these bits
    [InlineData(ControllerShortcuts.A | 0x0100, false)]  // shoulder bits are not reported by every pad
    public void Only_combos_or_the_home_button_are_acceptable(int mask, bool expected) =>
        Assert.Equal(expected, ControllerShortcuts.IsAcceptable((ushort)mask));

    [Fact]
    public void The_same_combo_cannot_serve_two_actions()
    {
        var current = Masks(menu: ControllerShortcuts.Back | ControllerShortcuts.Y);
        Assert.Equal(ShortcutSlot.Menu, ControllerShortcuts.FindConflict(ShortcutSlot.Exit, ControllerShortcuts.Back | ControllerShortcuts.Y, current));
    }

    [Fact]
    public void A_combo_that_contains_or_is_inside_another_collides()
    {
        // Start + Back is held on the way to Start + Back + Y: both would fire together.
        var current = Masks(exit: ControllerShortcuts.Start | ControllerShortcuts.Back);
        Assert.Equal(ShortcutSlot.Exit,
            ControllerShortcuts.FindConflict(ShortcutSlot.Menu, ControllerShortcuts.Start | ControllerShortcuts.Back | ControllerShortcuts.Y, current));
        Assert.Equal(ShortcutSlot.Exit,
            ControllerShortcuts.FindConflict(ShortcutSlot.Home, ControllerShortcuts.Start | ControllerShortcuts.Back, current));
    }

    [Fact]
    public void Sharing_one_button_is_fine_and_an_unset_shortcut_never_collides()
    {
        var current = Masks(menu: ControllerShortcuts.Back | ControllerShortcuts.Y);
        Assert.Null(ControllerShortcuts.FindConflict(ShortcutSlot.Exit, ControllerShortcuts.Start | ControllerShortcuts.Back, current));
        Assert.Null(ControllerShortcuts.FindConflict(ShortcutSlot.Home, ControllerShortcuts.Guide, current));
        Assert.False(ControllerShortcuts.Overlaps(0, 0));
    }

    [Fact]
    public void Re_picking_a_slot_does_not_collide_with_itself()
    {
        var current = Masks(menu: ControllerShortcuts.Back | ControllerShortcuts.Y);
        Assert.Null(ControllerShortcuts.FindConflict(ShortcutSlot.Menu, ControllerShortcuts.Back | ControllerShortcuts.Y, current));
    }

    [Theory]
    [InlineData(ControllerShortcuts.Back | ControllerShortcuts.Y, false, "Select + Y")]
    [InlineData(ControllerShortcuts.Back | ControllerShortcuts.Y, true, "Create + △")]
    [InlineData(ControllerShortcuts.Start | ControllerShortcuts.Back, false, "Select + Start")]
    [InlineData(ControllerShortcuts.Start | ControllerShortcuts.Back, true, "Create + Options")]
    [InlineData(ControllerShortcuts.Guide, false, "Xbox")]
    [InlineData(ControllerShortcuts.Guide, true, "PS")]
    [InlineData(0, false, "")]
    public void Combos_are_named_for_the_pad_in_use(int mask, bool playStation, string expected) =>
        Assert.Equal(expected, ControllerShortcuts.Format((ushort)mask, playStation));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(70000, 0)]
    [InlineData(0x0001, 0)]                                  // unknown bits are dropped
    [InlineData(0x0020 | 0x8000, 0x8020)]
    public void Saved_values_are_cleaned_up_on_load(int raw, int expected) =>
        Assert.Equal((ushort)expected, ControllerShortcuts.Sanitize(raw));

    [Fact]
    public void Capture_reports_the_whole_combo_once_the_pad_is_let_go()
    {
        var capture = new ShortcutCapture();
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));                       // armed
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back | ControllerShortcuts.Y))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Y))));   // released one first: still counts both
        Assert.Equal((ushort)(ControllerShortcuts.Back | ControllerShortcuts.Y), capture.Feed(Devices(("xinput:0", 0))));
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));                       // reported only once
    }

    [Fact]
    public void Capture_ignores_a_button_still_held_from_before_it_opened()
    {
        var capture = new ShortcutCapture();
        // The A that clicked "Set" is still down when capturing starts.
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.A))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.A))));
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));                       // released: now armed, and nothing was captured
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Y | ControllerShortcuts.B))));
        Assert.Equal((ushort)(ControllerShortcuts.Y | ControllerShortcuts.B), capture.Feed(Devices(("xinput:0", 0))));
    }

    [Fact]
    public void Capture_ignores_the_dpad_and_the_stick()
    {
        var capture = new ShortcutCapture();
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));
        Assert.Null(capture.Feed(Devices(("xinput:0", 0x0001 | 0x0008))));         // D-pad up + right
        Assert.Null(capture.Feed(Devices(("xinput:0", 0))));
    }

    [Fact]
    public void Capture_does_not_combine_simultaneous_inputs_from_two_controllers()
    {
        var capture = new ShortcutCapture();
        Assert.Null(capture.Feed(Devices(("xinput:0", 0), ("xinput:1", 0))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back), ("xinput:1", ControllerShortcuts.Y))));
        Assert.Equal(ControllerShortcuts.Back, capture.CurrentHeld);
        Assert.Equal(ControllerShortcuts.Back,
            capture.Feed(Devices(("xinput:0", 0), ("xinput:1", ControllerShortcuts.Y))));

        Assert.Null(capture.Feed(Devices(("xinput:0", 0), ("xinput:1", ControllerShortcuts.Y))));
        Assert.Equal(ControllerShortcuts.Y, capture.CurrentHeld);
        Assert.Equal(ControllerShortcuts.Y, capture.Feed(Devices(("xinput:0", 0), ("xinput:1", 0))));
    }

    [Fact]
    public void A_held_unrelated_controller_does_not_delay_capture_on_an_armed_device()
    {
        var capture = new ShortcutCapture();
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back), ("xinput:1", 0))));
        Assert.Null(capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back), ("xinput:1", ControllerShortcuts.Y))));
        Assert.Equal(ControllerShortcuts.Y, capture.CurrentHeld);
        Assert.Equal(ControllerShortcuts.Y, capture.Feed(Devices(("xinput:0", ControllerShortcuts.Back), ("xinput:1", 0))));
    }

    [Fact]
    public void Disconnecting_a_pad_finishes_its_capture_without_using_another_pads_buttons()
    {
        var capture = new ShortcutCapture();
        Assert.Null(capture.Feed(Devices(("sony:path", 0), ("xinput:1", 0))));
        Assert.Null(capture.Feed(Devices(("sony:path", ControllerShortcuts.Back), ("xinput:1", 0))));
        Assert.Equal(ControllerShortcuts.Back, capture.Feed(Devices(("xinput:1", ControllerShortcuts.Y))));

        Assert.Null(capture.Feed(Devices(("xinput:1", ControllerShortcuts.Y))));
        Assert.Equal(ControllerShortcuts.Y, capture.Feed(Devices(("xinput:1", 0))));
    }

    [Fact]
    public void A_combo_must_be_held_by_one_device()
    {
        Assert.False(ControllerShortcuts.IsHeldOnAnyDevice(
            ControllerShortcuts.Back | ControllerShortcuts.Y,
            [ControllerShortcuts.Back, ControllerShortcuts.Y]));
        Assert.True(ControllerShortcuts.IsHeldOnAnyDevice(
            ControllerShortcuts.Back | ControllerShortcuts.Y,
            [ControllerShortcuts.Back, ControllerShortcuts.Back | ControllerShortcuts.Y]));
    }

    [Theory]
    [InlineData(0x8000, 0x8020)]
    [InlineData(0x4000, 0x4020)]
    [InlineData(0x0010, 0x0030)]
    public void A_partial_virtual_pad_cannot_hide_a_complete_native_chord(int partial, int complete)
    {
        var capture = new ShortcutCapture();
        capture.Feed(Devices(("xinput:0", 0), ("sony:a", 0)));
        capture.Feed(Devices(("xinput:0", (ushort)partial), ("sony:a", 0)));
        capture.Feed(Devices(("xinput:0", (ushort)partial), ("sony:a", (ushort)complete)));
        Assert.Equal((ushort)complete, capture.CurrentHeld);
        Assert.Equal((ushort)complete, capture.Feed(Devices(("xinput:0", 0), ("sony:a", 0))));
    }

    [Fact]
    public void The_diagnostic_keeps_create_evidence_per_source_until_disconnect()
    {
        var test = new ShortcutObservations();
        Assert.True(test.Observe("sony:pad-a", ControllerShortcuts.Back));
        Assert.False(test.Observe("xinput:0", ControllerShortcuts.Y));
        Assert.False(test.Observe("sony:pad-b", ControllerShortcuts.Start));
        test.EndSample();
        Assert.True(test.Observe("sony:pad-a", 0));
        Assert.False(test.Observe("xinput:0", 0));
        test.EndSample();
        Assert.True(test.Observe("xinput:0", ControllerShortcuts.Back));
        test.EndSample();
        Assert.False(test.Observe("sony:pad-a", 0));
        Assert.True(test.Observe("xinput:0", 0));
    }

    [Fact]
    public void Source_names_only_expose_a_slot_or_a_session_local_alias()
    {
        const string path = @"\\?\hid#vid_054c&pid_0ce6#private-device-instance";
        Assert.Equal("XInput 1", ShortcutDiagnostics.Source("xinput:0"));
        Assert.Equal(ShortcutDiagnostics.Source(path), ShortcutDiagnostics.Source("sony:" + path));
        Assert.Matches(@"^HID #[0-9A-F]{8}$", ShortcutDiagnostics.Source(path));
        Assert.Equal("0x8020 · Create + △", ShortcutDiagnostics.Bits(0x8021, true));
    }

    [Theory]
    [InlineData(ControllerShortcuts.A)]
    [InlineData(ControllerShortcuts.B)]
    [InlineData(ControllerShortcuts.X)]
    [InlineData(ControllerShortcuts.Y)]
    public void A_chord_must_not_select_a_row_go_back_mute_or_start_a_tour(ushort face)
    {
        const ushort create = ControllerShortcuts.Back;
        var both = (ushort)(face | create);
        var guard = new ShortcutNavigation([both]);
        ushort Read(ushort buttons, bool primed = true)
        {
            guard.Observe(buttons);
            return guard.Read(buttons, primed);
        }
        Assert.Equal(0, Read(both, false));
        Assert.Equal(0, Read(face));
        Assert.Equal(0, Read(0));
        Assert.Equal(0, Read(face));
        Assert.Equal(0, Read(both)); // Face first.
        Assert.Equal(0, Read(face));
        Assert.Equal(0, Read(0));
        Assert.Equal(0, Read(create));
        Assert.Equal(0, Read(both)); // Create first.
        Assert.Equal(0, Read(create));
        Assert.Equal(0, Read(0));
        Assert.Equal(0, Read(face));
        Assert.Equal(0, Read(0, false)); // Disconnect or loss of focus.
        Assert.Equal(0, Read(face));
        Assert.Equal(face, Read(0)); // A separate tap still works.
        Assert.Equal(0, Read(0));
    }

    [Fact]
    public void Navigation_ignores_a_modifier_on_another_pad_and_keeps_unbound_buttons_immediate()
    {
        const ushort y = ControllerShortcuts.Y, back = ControllerShortcuts.Back, a = ControllerShortcuts.A;
        var guard = new ShortcutNavigation([back | y, back | ControllerShortcuts.Start]);
        guard.Observe(y);
        guard.Observe(back);
        Assert.Equal(0, guard.Read(y, true));
        Assert.Equal(y, guard.Read(0, true));
        Assert.Equal(a, guard.Read(a, true));
        Assert.Equal(0, guard.Read(0, true));
        Assert.Equal(y, new ShortcutNavigation([]).Read(y, true));
    }
}
