using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionMenuTargetTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task Disconnect_requires_two_live_fallbacks_and_ignores_resume_noise(bool locked, bool back, bool offer)
    {
        var fallback = SessionMenuTarget.Select([Screen("PC", "desk", true)], "TV", false, Bounds);
        var tv = SessionMenuTarget.Select([Screen("TV", "new", true)], "TV", false, Bounds);
        var calls = 0;
        var result = await SessionMenuTarget.CheckDisconnectAsync(
            () => Task.FromResult(++calls == 1 && locked ? SessionMenuTarget.Unavailable : calls == 2 && back ? tv : fallback),
            (_, _) => Task.CompletedTask, CancellationToken.None);
        Assert.Equal(offer, result is not null);
        Assert.Equal(locked ? 1 : 2, calls);
    }

    [Fact]
    public async Task Stop_or_later_display_event_cancels_the_old_probe()
    {
        using var cts = new CancellationTokenSource();
        var fallback = SessionMenuTarget.Select([Screen("PC", "desk", true)], "TV", false, Bounds);
        var result = SessionMenuTarget.CheckDisconnectAsync(
            () => { cts.Cancel(); return Task.FromResult(fallback); }, (_, token) => Task.Delay(0, token), cts.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
    }

    private static MonitorInfo Screen(string id, string name, bool primary = false, bool active = true) => new()
    {
        Name = name, MonitorId = id, IsPrimary = primary, IsActive = active,
        ActiveLayout = active ? new LayoutEntry(name, id, "", 32, 1920, 1080, 60, primary ? 0 : -1920, 0) : null
    };

    private static ScreenRect Bounds(string name) =>
        new() { Width = 1920, Height = 1080, X = name == "desk" ? 0 : -1920 };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_menu_uses_the_current_name_and_coordinates_of_the_selected_device(bool preview)
    {
        var selected = Screen("TV", "new");
        List<string> requests = [];
        var target = SessionMenuTarget.Select([Screen("PC", "desk", true), selected], "tv", preview,
            name => { requests.Add(name); return Bounds(name); });
        Assert.Same(selected, target.Display);
        Assert.Equal(-1920, target.Bounds!.X);
        Assert.Equal(["new"], requests);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_primary_can_host_the_menu_but_cannot_inherit_the_game_TVs_controls(bool preview, bool disconnected)
    {
        var primary = Screen("PC", "desk", true);
        var screens = new List<MonitorInfo> { primary };
        if (!disconnected) screens.Add(Screen("TV", "sleeping", active: false));
        var target = SessionMenuTarget.Select(screens, "TV", preview, Bounds);
        Assert.Same(preview ? primary : null, target.Display);
        Assert.Equal(0, target.Bounds!.X);
    }

    [Fact]
    public void Ambiguous_or_inconsistent_primary_displays_offer_recovery_without_display_controls()
    {
        var primary = Screen("PC", "desk", true);
        MonitorInfo[][] ambiguous =
        [
            [], [Screen("other", "none")], [primary, Screen("second", "other", true)],
            [primary, Screen("clone", "desk")], [primary, Screen("pc", "other")]
        ];
        foreach (var screens in ambiguous)
            Assert.Same(SessionMenuTarget.Unavailable, SessionMenuTarget.Select(screens, "missing", true, Bounds));
        Assert.Same(SessionMenuTarget.Unavailable, SessionMenuTarget.Select([primary], "PC", true, _ => null));
        Assert.Same(SessionMenuTarget.Unavailable, SessionMenuTarget.Select([primary], "PC", true, _ => Bounds("other")));
    }

    [Fact]
    public async Task Repeated_home_requests_open_once_with_the_latest_display_coordinates()
    {
        var lookup = new SessionMenuLookup();
        var delayed = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = TimeSpan.FromSeconds(10);
        var original = lookup.ShowHomeAsync(() => delayed.Task, wait, Fail);
        Assert.Null(await lookup.ShowHomeAsync(() => throw new InvalidOperationException(), wait, Fail));
        var renamed = Screen("TV", "new");
        delayed.SetResult(SessionMenuTarget.Select([renamed], "TV", false, Bounds));
        var target = await original;
        Assert.Same(renamed, target!.Display);
        Assert.Equal(-1920, target.Bounds!.X);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Switching_between_home_and_the_overlay_discards_the_earlier_request(bool homeFirst)
    {
        var lookup = new SessionMenuLookup();
        var delayed = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = TimeSpan.FromSeconds(10);
        Task<SessionMenuTarget?> Open(bool home, Task<SessionMenuTarget> read) => home
            ? lookup.ShowHomeAsync(() => read, wait, Fail)
            : lookup.ToggleAsync(() => read, wait, Fail);
        var old = Open(homeFirst, delayed.Task);
        var current = SessionMenuTarget.Select([Screen("PC", "desk", true)], "TV", false, Bounds);
        Assert.Same(current, await Open(!homeFirst, Task.FromResult(current)));
        Assert.Null(current.Display);
        Assert.Equal(0, current.Bounds!.X);
        delayed.SetException(new IOException("old display"));
        Assert.Null(await old);
    }

    [Fact]
    public async Task Restoring_or_timing_out_while_reopening_home_never_shows_a_stale_target()
    {
        var lookup = new SessionMenuLookup();
        var delayed = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var old = lookup.ShowHomeAsync(() => delayed.Task, TimeSpan.FromSeconds(10), Fail);
        lookup.Cancel();
        List<Exception> errors = [];
        var fallback = await lookup.ShowHomeAsync(() => delayed.Task, TimeSpan.Zero, errors.Add);
        Assert.Same(SessionMenuTarget.Unavailable, fallback);
        Assert.IsType<TimeoutException>(Assert.Single(errors));
        delayed.SetResult(SessionMenuTarget.Select([Screen("TV", "new")], "TV", false, Bounds));
        Assert.Null(await old);
    }

    [Fact]
    public async Task Toggling_again_cancels_the_first_open_and_late_results_cannot_cancel_a_new_one()
    {
        var request = new SessionMenuLookup();
        var original = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = TimeSpan.FromSeconds(10);
        var first = request.ToggleAsync(() => original.Task, wait, Fail);
        Assert.Null(await request.ToggleAsync(() => throw new InvalidOperationException(), wait, Fail));
        var second = request.ToggleAsync(() => next.Task, wait, Fail);
        original.SetException(new IOException());
        Assert.Null(await first);
        var target = new SessionMenuTarget(Screen("TV", "new"), Bounds("new"));
        next.SetResult(target);
        Assert.Same(target, await second);
    }

    [Fact]
    public async Task Starting_a_session_or_opening_task_view_discards_a_delayed_menu()
    {
        var request = new SessionMenuLookup();
        var slow = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var open = request.ToggleAsync(() => slow.Task, TimeSpan.FromSeconds(10), Fail);
        request.Cancel();
        slow.SetResult(SessionMenuTarget.Unavailable);
        Assert.Null(await open);
    }

    [Fact]
    public async Task A_stalled_or_failed_driver_cannot_hide_recovery_actions()
    {
        var request = new SessionMenuLookup();
        var slow = new TaskCompletionSource<SessionMenuTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
        List<Exception> errors = [];
        Assert.Same(SessionMenuTarget.Unavailable, await request.ToggleAsync(() => slow.Task, TimeSpan.Zero, errors.Add));
        Assert.IsType<TimeoutException>(Assert.Single(errors));
        slow.SetResult(SessionMenuTarget.Unavailable);
        Assert.Same(SessionMenuTarget.Unavailable, await request.ToggleAsync(() => throw new IOException(), TimeSpan.Zero, errors.Add));
        Assert.IsType<IOException>(errors[1]);
        var ready = new SessionMenuTarget(Screen("PC", "desk", true), Bounds("desk"));
        Assert.Same(ready, await request.ToggleAsync(() => Task.FromResult(ready), TimeSpan.Zero, Fail));
    }

    private static void Fail(Exception ex) => Assert.Fail(ex.Message);

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(-3840, -600, 3840, 2160)]
    [InlineData(1920, 0, 1080, 1920)]
    public void Compact_panel_stays_on_the_game_display(int x, int y, int width, int height)
    {
        var area = new ScreenRect { X = x, Y = y, Width = width, Height = height };
        var panel = SessionMenuTarget.PanelBounds(area);
        Assert.InRange(panel.X, x, x + width - panel.Width);
        Assert.InRange(panel.Y, y, y + height - panel.Height);
        Assert.InRange(Math.Abs(panel.Width - panel.Height * 600d / 960), 0, 1);
        if (width > height) Assert.True(panel.Width < width / 2);
    }
}
