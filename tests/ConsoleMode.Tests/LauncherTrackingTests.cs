using ConsoleMode.Services;
using static ConsoleMode.Services.PlayniteExitPolicy;

namespace ConsoleMode.Tests;

public sealed class LauncherTrackingTests
{
    [Theory]
    [InlineData("Steam Big Picture", "Chrome_WidgetWin_1", false, "steamwebhelper", true)]
    [InlineData("Steam", "SDL_app", true, "steam", true)]
    [InlineData("Steam", "SDL_app", false, "steam", false)]
    [InlineData("Game", "SDL_app", true, "another-game", false)]
    [InlineData("Big Picture guide", "Chrome_WidgetWin_1", true, "browser", false)]
    [InlineData("Big Picture", "SDL_app", true, null, false)]
    public void Fullscreen_or_title_alone_cannot_select_an_unrelated_window(string title, string cls,
        bool fullscreen, string? owner, bool expected) =>
        Assert.Equal(expected, SteamShutdown.IsBigPictureCandidate(title, cls, fullscreen, owner));

    [Theory]
    [InlineData(12, 12, true, false, 300000, WindowState.Showing)]
    [InlineData(12, 12, true, false, 100000, WindowState.Unknown)]
    [InlineData(12, 12, true, true, 300000, WindowState.PutAway)]
    [InlineData(12, 12, false, false, 0, WindowState.PutAway)]
    [InlineData(12, 14, true, false, 300000, WindowState.Unknown)]
    [InlineData(12, 0, false, false, 0, WindowState.Unknown)]
    [InlineData(0, 0, false, false, 0, WindowState.Unknown)]
    public void Playnite_reuse_requires_the_same_live_window_owner(uint cached, uint current, bool visible,
        bool minimized, long area, WindowState expected) =>
        Assert.Equal(expected, Observe(cached, current, visible, minimized, area));

    [Fact]
    public void A_visible_window_needs_no_process_poll_and_an_invalid_window_is_rechecked_immediately()
    {
        Assert.False(NeedsLookup(WindowState.Showing, null, 0));
        Assert.False(NeedsLookup(WindowState.Showing, 0, 100000));
        Assert.True(NeedsLookup(WindowState.Unknown, 100000, 100001));
        Assert.True(NeedsLookup(WindowState.PutAway, null, 0));
        Assert.False(NeedsLookup(WindowState.PutAway, 0, 29999));
        Assert.True(NeedsLookup(WindowState.PutAway, 0, 30000));
    }

    [Fact]
    public void A_minute_of_hidden_Playnite_runs_two_replacement_checks_at_the_normal_poll_rate()
    {
        long? previous = null;
        var count = 0;
        for (var now = 0; now < 60000; now += 2000)
        {
            if (!NeedsLookup(WindowState.PutAway, previous, now)) continue;
            previous = now;
            count++;
        }
        Assert.Equal(2, count);
    }
}
