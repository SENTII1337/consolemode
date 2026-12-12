using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class ActivationSignalsTests
{
    [Theory]
    [InlineData("", "Show", true)]
    [InlineData("--tray", "Tray", false)]
    [InlineData("--START", "Start", false)]
    [InlineData("--stop", "Stop", true)]
    [InlineData("consolemode://menu", "Menu", false)]
    [InlineData("consolemode://START?x=3", "Start", false)]
    [InlineData("consolemode://show", "Show", true)]
    [InlineData("consolemode://stop", "Stop", true)]
    [InlineData("consolemode://unknown", "Show", true)]
    public void Normal_and_protocol_launches_share_actions(string argument, string expected, bool opening)
    {
        var request = ActivationSignals.Parse(argument == "" ? [] : [argument]);
        Assert.Equal(expected, request.ToString());
        Assert.Equal(opening, ActivationSignals.ShowOpening(request));
    }

    [Fact]
    public void Stop_has_priority_even_if_a_start_or_tray_argument_completes_the_request()
    {
        Assert.Equal(ActivationAction.Stop, ActivationSignals.Parse(["--stop", "--tray", "consolemode://start"]));
        Assert.Equal(ActivationAction.Stop, ActivationSignals.Parse(["--start", "consolemode://stop"]));
        Assert.Equal(ActivationAction.Start, ActivationSignals.Parse(["--tray", "--start"]));
        Assert.Equal(ActivationAction.Menu, ActivationSignals.Parse(["--tray", "consolemode://menu"]));
    }

    [Theory]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    public void Cold_menu_requests_leave_setup_and_recovery_visible(bool setup, bool displays, bool warning, bool preview) =>
        Assert.Equal(preview, ActivationSignals.CanPreview(setup, displays, warning));

    [Fact]
    public void A_pending_stop_consumes_stale_starts_and_menus_without_replaying_them()
    {
        using var signals = new ActivationSignals();
        signals.Send(ActivationAction.Menu);
        signals.Send(ActivationAction.Start);
        signals.Send(ActivationAction.Stop);
        signals.Send(ActivationAction.Start);
        Assert.Equal(ActivationAction.Stop, signals.TakeInitial(ActivationAction.Start));
        Assert.Equal(ActivationAction.Tray, signals.TakeInitial(ActivationAction.Tray));
    }

    [Fact]
    public void Repeated_menu_requests_during_loading_open_once_and_background_start_is_silent()
    {
        using var signals = new ActivationSignals();
        signals.Send(ActivationAction.Tray);
        Assert.Equal(ActivationAction.Tray, signals.TakeInitial(ActivationAction.Tray));
        signals.Send(ActivationAction.Menu);
        signals.Send(ActivationAction.Menu);
        Assert.Equal(ActivationAction.Menu, signals.TakeInitial(ActivationAction.Tray));
        Assert.Equal(ActivationAction.Show, signals.TakeInitial(ActivationAction.Show));
    }

    [Fact]
    public async Task A_request_between_the_initial_check_and_registration_is_delivered()
    {
        using var signals = new ActivationSignals();
        var completion = new TaskCompletionSource<ActivationAction>(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.Equal(ActivationAction.Tray, signals.TakeInitial(ActivationAction.Tray));
        signals.Send(ActivationAction.Show);
        signals.Listen(a => completion.TrySetResult(a));
        Assert.Equal(ActivationAction.Show, await completion.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task A_second_set_of_windows_handles_can_notify_before_and_after_loading()
    {
        if (!OperatingSystem.IsWindows()) return;
        var prefix = @"Local\ConsoleMode.Tests." + Guid.NewGuid().ToString("N") + ".";
        using var receiver = new ActivationSignals(prefix);
        using (var startup = new ActivationSignals(prefix)) startup.Send(ActivationAction.Stop);
        Assert.Equal(ActivationAction.Stop, receiver.TakeInitial(ActivationAction.Start));

        var completion = new TaskCompletionSource<ActivationAction>(TaskCreationOptions.RunContinuationsAsynchronously);
        receiver.Listen(a => completion.TrySetResult(a));
        using (var running = new ActivationSignals(prefix)) running.Send(ActivationAction.Menu);
        Assert.Equal(ActivationAction.Menu, await completion.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }
}
