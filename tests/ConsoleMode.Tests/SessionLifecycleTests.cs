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
