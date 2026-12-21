using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GuideButtonGestureTests
{
    private const ushort Guide = ControllerShortcuts.Guide;
    private static GuideButtonSample Pad(ushort buttons = 0, string device = "sony") => new(device, buttons);

    [Fact]
    public void One_tap_waits_for_a_possible_second_tap_and_only_requests_Steam()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 10));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 50));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 400));
        Assert.Equal(GuideButtonAction.Steam, gesture.Update([Pad()], 401));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 1000));
    }

    [Fact]
    public void Two_released_taps_show_the_main_window_without_a_Steam_or_overlay_request()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        gesture.Update([Pad()], 50);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 200));
        Assert.Equal(GuideButtonAction.ShowConsoleMode, gesture.Update([Pad()], 250));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 700));
    }

    [Fact]
    public void Holding_for_exactly_five_seconds_opens_the_overlay_once_and_release_does_not_open_Steam()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 5009));
        Assert.Equal(GuideButtonAction.ConsoleOverlay, gesture.Update([Pad(Guide)], 5010));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 9000));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 9100));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 10000));
    }

    [Fact]
    public void A_medium_hold_is_neither_a_tap_nor_an_overlay_request()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 2000));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 3000));
    }

    [Fact]
    public void An_initially_held_or_reconnected_button_cannot_trigger()
    {
        var gesture = new GuideButtonGesture();
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 0));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 6000));
        gesture.Update([Pad()], 6100);
        gesture.Update([Pad(Guide)], 6200);
        gesture.Update([], 6300);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 6400));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 12000));
    }

    [Fact]
    public void A_second_pad_or_virtual_mirror_cannot_complete_the_first_pads_double_tap()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad(), Pad(device: "xinput")], 0);
        gesture.Update([Pad(Guide), Pad(device: "xinput")], 10);
        gesture.Update([Pad(), Pad(device: "xinput")], 50);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(), Pad(Guide, "xinput")], 200));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(), Pad(device: "xinput")], 250));
        Assert.Equal(GuideButtonAction.Steam, gesture.Update([Pad(), Pad(device: "xinput")], 401));
    }

    [Fact]
    public void Face_button_chords_cancel_a_pending_tap_and_do_not_become_a_long_hold()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        gesture.Update([Pad()], 50);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide | ControllerShortcuts.A)], 100));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 1000));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 7000));
    }

    [Fact]
    public void Lock_capture_or_setting_changes_can_cancel_the_entire_pending_sequence()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        gesture.Update([Pad()], 50);
        gesture.Reset();
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 200));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 250));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 1000));
    }

    [Fact]
    public void Clock_rollback_drops_pending_input()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 100);
        gesture.Update([Pad(Guide)], 200);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 0));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 6000));
    }

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(false, 0, true)]
    [InlineData(true, 1091500, false)]
    [InlineData(false, 1091500, false)]
    [InlineData(true, null, false)]
    [InlineData(false, null, true)]
    [InlineData(true, -1, false)]
    public void A_game_or_unknown_Steam_state_keeps_Steams_native_overlay(bool running, int? appId, bool open) =>
        Assert.Equal(open, GuideButtonGesture.OpenBigPicture(running, appId));

    [Fact]
    public void The_setting_defaults_to_the_requested_layout_and_can_be_disabled_persistently()
    {
        Assert.True(new AppConfig().GuideButtonGestures);
        var config = JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(new AppConfig { GuideButtonGestures = false }));
        Assert.False(config!.GuideButtonGestures);
    }

    [Fact]
    public void Guide_sampling_still_reads_XInput_when_every_legacy_binding_is_disabled()
    {
        var holds = new ShortcutHolds();
        var gesture = new GuideButtonGesture();
        var samples = new List<GuideButtonSample>();
        GuideButtonAction Poll(ushort buttons, long time)
        {
            holds.BeginSample(slot => slot == 0 ? buttons : null, readUnbound: true);
            holds.CopyGuideSamples(samples);
            return gesture.Update(samples, time);
        }
        Assert.False(holds.Enabled);
        Poll(0, 0); Poll(Guide, 10); Poll(0, 50);
        Assert.Equal(GuideButtonAction.Steam, Poll(0, 401));
        Assert.False(holds.Enabled);
    }

    [Fact]
    public void Holding_the_second_press_opens_only_the_overlay_after_five_seconds()
    {
        var gesture = new GuideButtonGesture();
        gesture.Update([Pad()], 0);
        gesture.Update([Pad(Guide)], 10);
        gesture.Update([Pad()], 50);
        gesture.Update([Pad(Guide)], 100);
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad(Guide)], 5099));
        Assert.Equal(GuideButtonAction.ConsoleOverlay, gesture.Update([Pad(Guide)], 5100));
        Assert.Equal(GuideButtonAction.None, gesture.Update([Pad()], 5200));
    }
}
