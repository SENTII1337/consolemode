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
}
