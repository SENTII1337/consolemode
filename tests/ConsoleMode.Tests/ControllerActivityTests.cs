using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControllerActivityTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Inactive_main_window_never_polls_live_diagnostics(bool sessionActive, bool testLeftOpen)
    {
        var activity = new ControllerActivity(false, sessionActive, false, testLeftOpen);
        Assert.False(activity.Diagnostics);
        Assert.False(activity.Hints);
        Assert.Equal(sessionActive, activity.Battery);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_session_menu_or_its_preview_refreshes_battery_and_controller_hints(bool active)
    {
        var activity = new ControllerActivity(false, active, true, true);
        Assert.True(activity.Battery);
        Assert.True(activity.Hints);
        Assert.False(activity.Diagnostics);
    }

    [Fact]
    public void The_test_resumes_only_when_the_window_with_the_test_is_active()
    {
        var home = new ControllerActivity(true, false, false, false);
        Assert.True(home.Hints);
        Assert.True(home.Battery);
        Assert.False(home.Diagnostics);
        var testing = home with { TestOpen = true };
        Assert.True(testing.Diagnostics);
        var hidden = testing with { MainActive = false };
        Assert.False(hidden.Diagnostics);
        Assert.False(hidden.Battery);
        Assert.True((hidden with { MainActive = true }).Diagnostics);
        Assert.False((hidden with { TestOpen = false, MainActive = true }).Diagnostics);
    }
}
