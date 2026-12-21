using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControllerAccessTests
{
    [Fact]
    public void The_system_keyboard_fits_after_a_resolution_change_including_negative_monitor_coordinates()
    {
        var fitted = ControllerAccessPolicy.FitKeyboard(new(800, 600, 1400, 500), new(0, 0, 1024, 768));
        Assert.Equal(new ControllerAccessPolicy.Rectangle(0, 268, 1024, 500), fitted);
        fitted = ControllerAccessPolicy.FitKeyboard(new(50, 900, 2000, 1200), new(-1280, -100, 1280, 720));
        Assert.Equal(new ControllerAccessPolicy.Rectangle(-1280, -100, 1280, 720), fitted);
        var original = new ControllerAccessPolicy.Rectangle(100, 100, 800, 300);
        Assert.Equal(original, ControllerAccessPolicy.FitKeyboard(original, new(0, 0, 0, 0)));
    }

    private static AccessPad Pad(bool click = false, bool keyboard = false, string source = "sony") =>
        new(new(source, 0, 0, 0, 0, click), keyboard, false);

    [Theory]
    [InlineData("Winlogon", "Winlogon", true, true, true)]
    [InlineData("Default", "Default", true, true, false)]
    [InlineData("Winlogon", "Default", true, true, false)]
    [InlineData("Winlogon", "Winlogon", false, true, false)]
    [InlineData("Winlogon", "Winlogon", true, false, false)]
    [InlineData("", "Winlogon", true, true, false)]
    public void Input_is_limited_to_the_system_signin_desktop(string own, string input, bool system, bool active, bool expected) =>
        Assert.Equal(expected, ControllerAccessPolicy.MaySend(own, input, system, active));

    [Fact]
    public void Holding_a_button_at_connect_does_not_type_or_click()
    {
        var gesture = new ControllerAccessGesture();
        Assert.False(gesture.Update([Pad(true)]).Click);
        Assert.False(gesture.Update([Pad(true)]).Click);
        gesture.Update([Pad()]);
        Assert.True(gesture.Update([Pad(true)]).Click);
        Assert.False(gesture.Update([Pad(true)]).Click);
    }

    [Fact]
    public void Repeated_confirmations_are_separate_clicks_without_right_click_conversion()
    {
        var gesture = new ControllerAccessGesture();
        gesture.Update([Pad()]);
        Assert.True(gesture.Update([Pad(true)]).Click);
        Assert.False(gesture.Update([Pad()]).Click);
        Assert.True(gesture.Update([Pad(true)]).Click);
    }

    [Fact]
    public void Keyboard_button_is_independent_from_confirm_and_requires_release()
    {
        var gesture = new ControllerAccessGesture();
        gesture.Update([Pad()]);
        var action = gesture.Update([Pad(keyboard: true)]);
        Assert.True(action.Keyboard);
        Assert.False(action.Click);
        Assert.False(gesture.Update([Pad(keyboard: true)]).Keyboard);
        gesture.Update([Pad()]);
        Assert.True(gesture.Update([Pad(keyboard: true)]).Keyboard);
    }

    [Fact]
    public void Disconnect_does_not_transfer_a_held_click_to_the_other_controller()
    {
        var gesture = new ControllerAccessGesture();
        gesture.Update([Pad()]);
        Assert.True(gesture.Update([Pad(true)]).Click);
        Assert.False(gesture.Update([Pad(true, source: "xinput")]).Click);
        Assert.False(gesture.Update([Pad(true, source: "xinput")]).Click);
        gesture.Update([Pad(source: "xinput")]);
        Assert.True(gesture.Update([Pad(true, source: "xinput")]).Click);
    }

    [Fact]
    public void Registration_preserves_other_accessibility_apps_and_removes_only_our_entry()
    {
        const string name = "ConsoleModeControllerAccess";
        Assert.Equal("narrator,osk," + name, ControllerAccessPolicy.Configuration("narrator, osk," + name.ToUpperInvariant(), name, true));
        Assert.Equal("narrator,osk", ControllerAccessPolicy.Configuration("narrator," + name + ",osk", name, false));
        Assert.Equal(name, ControllerAccessPolicy.Configuration(null, name, true));
    }

    [Fact]
    public void Dpad_motion_continues_on_hold_requires_neutral_on_connect_and_cancels_on_disconnect()
    {
        var gesture = new ControllerAccessGesture();
        var neutral = Pad();
        var down = new AccessPad(new("sony", 0, 0, 0, 0, false), false, false, Down: true);
        Assert.False(gesture.Update([down]).Down);
        Assert.False(gesture.Update([neutral]).Down);
        for (var frame = 0; frame < 120; frame++) Assert.True(gesture.Update([down]).Down);
        Assert.False(gesture.Update([neutral]).Down);
        var otherDown = new AccessPad(new("xinput", 0, 0, 0, 0, false), false, false, Down: true);
        Assert.False(gesture.Update([otherDown]).Down);
        Assert.False(gesture.Update([Pad(source: "xinput")]).Down);
        Assert.True(gesture.Update([otherDown]).Down);
    }

    [Theory]
    [InlineData(0, 0x0001)]
    [InlineData(1, 0x0009)]
    [InlineData(2, 0x0008)]
    [InlineData(4, 0x0002)]
    [InlineData(6, 0x0004)]
    [InlineData(8, 0x0000)]
    public void Sony_dpad_reads_only_the_hat_and_ignores_left_stick_motion(byte hat, ushort expected)
    {
        var usb = new byte[ControllerMapping.DualSenseUsbReportLength];
        usb[0] = 0x01;
        usb[1] = 0;   // left stick pushed hard left
        usb[2] = 255; // left stick pushed hard down
        usb[8] = hat;
        Assert.Equal(expected, ControllerMapping.SonyDpad(usb, dualSense: true, usb.Length));

        var bluetooth = new byte[78];
        bluetooth[0] = 0x31;
        bluetooth[2] = 255; // left stick pushed hard right
        bluetooth[3] = 0;   // left stick pushed hard up
        bluetooth[9] = hat;
        Assert.Equal(expected, ControllerMapping.SonyDpad(bluetooth, dualSense: true, bluetooth.Length));
    }

    [Fact]
    public void Dpad_motion_is_continuous_time_based_and_has_equal_diagonal_speed()
    {
        var action = new AccessAction(0, 0, false, false, false, Up: true, Right: true);
        var diagonal = ControllerAccessPolicy.PointerAxes(action);
        Assert.Equal(.8, Math.Sqrt(diagonal.X * diagonal.X + diagonal.Y * diagonal.Y), 8);
        Assert.Equal((0, 0), ControllerAccessPolicy.PointerAxes(default));
        Assert.Equal((0, 0), ControllerAccessPolicy.PointerAxes(action with { Down = true, Left = true }));
        Assert.Equal((.25, -.4), ControllerAccessPolicy.PointerAxes(action with { Up = false, Right = false, X = .25, Y = -.4 }));
        var axes = ControllerAccessPolicy.PointerAxes(action with { Right = false });
        var motion = new PointerMotion();
        var distance = 0;
        for (var frame = 0; frame < 60; frame++)
        {
            var delta = motion.Step(axes.X, axes.Y, 1.0 / 60, 768);
            Assert.True(delta.Dy < 0); // Every frame moves, rather than waiting for key repeat.
            distance -= delta.Dy;
        }
        Assert.InRange(distance, 450, 520);
    }
}
