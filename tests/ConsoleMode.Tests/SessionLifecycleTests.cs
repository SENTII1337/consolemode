using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionLifecycleTests
{
    [Theory]
    [InlineData("bigPicture", true)]
    [InlineData("playnite", true)]
    [InlineData("xboxMode", false)]
    [InlineData("customApp", false)]
    public void Missing_launcher_requires_grace_and_consecutive_absences(string mode, bool detects)
    {
        var now = DateTime.Now;
        var state = new Models.ConsoleRuntimeState { FullscreenMode = mode, LaunchTime = now };
        Assert.False(ConsoleMenuSession.LostBeforeWindow(state, now.AddSeconds(89), () => throw new Exception()));
        now = now.AddSeconds(90);
        Assert.False(ConsoleMenuSession.LostBeforeWindow(state, now, () => false));
        Assert.False(ConsoleMenuSession.LostBeforeWindow(state, now, () => true));
        Assert.False(ConsoleMenuSession.LostBeforeWindow(state, now, () => false));
        Assert.Equal(detects, ConsoleMenuSession.LostBeforeWindow(state, now, () => false));
        state.HasAppeared = true;
        Assert.False(ConsoleMenuSession.LostBeforeWindow(state, now, () => throw new Exception()));
    }

    [Fact]
    public async Task A_lock_during_start_leaves_a_rollback_that_no_restore_request_covers()
    {
        var operations = new SessionOperations();
        var desktopChanged = false;
        var start = operations.StartAsync(async token =>
        {
            desktopChanged = true;
            await Task.Delay(Timeout.Infinite, token);
        });
        operations.Suspend();
        await start.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(operations.Busy); // nobody queued a restore
        Assert.Equal(InterruptedSession.RollBack, SessionLifecycle.AfterInterruption(false, desktopChanged, false, false));
    }

    [Theory]
    [InlineData(true, true, false, false, InterruptedSession.None)]  // still starting or restoring
    [InlineData(false, false, false, false, InterruptedSession.None)] // desktop untouched
    [InlineData(false, true, true, true, InterruptedSession.None)]   // healthy session
    [InlineData(false, true, true, false, InterruptedSession.Watch)] // refused restore stopped the loop
    [InlineData(false, true, false, false, InterruptedSession.RollBack)]
    internal void Interrupted_session_is_finished_once(bool changing, bool desktopChanged, bool consoleActive, bool watched,
        InterruptedSession expected) =>
        Assert.Equal(expected, SessionLifecycle.AfterInterruption(changing, desktopChanged, consoleActive, watched));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Successful_session_with_or_without_confirmation(bool prompt)
    {
        var flow = new SessionLifecycle();
        Assert.Equal(SessionPhase.Desktop, flow.Phase);
        flow.MoveTo(SessionPhase.Preparing);
        if (prompt) flow.MoveTo(SessionPhase.Confirming);
        flow.MoveTo(SessionPhase.Active);
        Assert.Throws<InvalidOperationException>(() => flow.MoveTo(SessionPhase.Preparing));
        Assert.Equal(SessionPhase.Active, flow.Phase);
        flow.MoveTo(SessionPhase.Restoring);
        flow.MoveTo(SessionPhase.Desktop);
    }

    [Fact]
    public void Failed_confirmation_and_incomplete_recovery_allow_a_manual_retry()
    {
        var flow = new SessionLifecycle();
        Assert.Throws<InvalidOperationException>(() => flow.MoveTo(SessionPhase.Active));
        flow.MoveTo(SessionPhase.Preparing);
        flow.MoveTo(SessionPhase.Confirming);
        flow.MoveTo(SessionPhase.Failed);
        flow.MoveTo(SessionPhase.Restoring);
        flow.MoveTo(SessionPhase.Failed);
        flow.MoveTo(SessionPhase.Restoring);
        flow.MoveTo(SessionPhase.Desktop);
        flow.MoveTo(SessionPhase.Restoring); // interrupted session at startup
        Assert.Throws<InvalidOperationException>(() => flow.MoveTo(SessionPhase.Preparing));
    }
}
