using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionIsolationTests
{
    private sealed class Process(int session, bool inaccessible = false) : IDisposable
    {
        public int Session => inaccessible ? throw new InvalidOperationException() : session;
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void Parent_account_and_inaccessible_processes_are_not_launcher_candidates()
    {
        Process[] all = [new(1), new(2), new(1, true)];
        var kept = SessionIdentity.Filter(all, 2, p => p.Session);
        Assert.Same(all[1], Assert.Single(kept));
        Assert.True(all[0].Disposed);
        Assert.True(all[2].Disposed);
        Assert.False(all[1].Disposed);
    }

    [Theory]
    [InlineData(2, 2, true, true)]
    [InlineData(2, 2, false, false)]
    [InlineData(2, 3, true, false)]
    [InlineData(2, -1, true, false)]
    public void Only_unlocked_active_console_can_control_hardware(int own, int active, bool unlocked, bool allowed) =>
        Assert.Equal(allowed, SessionIdentity.MayControl(own, active, unlocked));

    [Fact]
    public void Control_addresses_distinguish_users_and_sessions()
    {
        Assert.NotEqual(SessionIdentity.Suffix("S-1-5-21-1", 2), SessionIdentity.Suffix("S-1-5-21-2", 2));
        Assert.NotEqual(SessionIdentity.Suffix("S-1-5-21-1", 2), SessionIdentity.Suffix("S-1-5-21-1", 3));
        Assert.Throws<ArgumentException>(() => SessionIdentity.Suffix("../other", 2));
    }

    [Fact]
    public void Click_and_sticks_cannot_be_combined_from_two_pads()
    {
        var owner = new ControllerPointerOwner();
        ControllerPointerSample first = new("sony", 0, 0, 0, 0, false);
        ControllerPointerSample other = new("xinput:0", 0, 0, 0, 0, false);
        owner.Select([first, other]);
        var move = first with { LeftX = 0.8 };
        var click = other with { A = true };
        Assert.Equal(move, owner.Select([move, click]));
        Assert.False(owner.Select([first, click]).A);
    }

    [Fact]
    public void Opening_button_and_reconnected_pad_must_be_released()
    {
        var owner = new ControllerPointerOwner();
        ControllerPointerSample held = new("xinput:0", 0, 0, 0, 0, true);
        Assert.False(owner.Select([held]).A);
        Assert.False(owner.Select([held with { A = false }]).A);
        Assert.True(owner.Select([held]).A);
        Assert.False(owner.Select([]).A);
        Assert.False(owner.Select([held]).A);
        owner.Select([held with { A = false }]);
        Assert.True(owner.Select([held]).A);
        owner.Reset();
        Assert.False(owner.Select([held]).A);
    }

    [Fact]
    public void A_physical_pad_and_its_mirror_produce_one_sample()
    {
        var owner = new ControllerPointerOwner();
        ControllerPointerSample native = new("sony", 0, 0, 0, 0, false);
        var mirror = native with { Source = "xinput:0" };
        owner.Select([native, mirror]);
        Assert.Equal("sony", owner.Select([native with { A = true }, mirror with { A = true }]).Source);
        Assert.False(owner.Select([native, mirror with { A = true }]).A);
    }

    [Fact]
    public void Restore_stops_applying_steps_after_the_active_session_changes()
    {
        var active = true;
        var calls = 0;
        var steps = new RestoreSteps(_ => { }, () => active);
        Assert.True(steps.Run("first", () => calls++));
        active = false;
        Assert.False(steps.Run("audio", () => calls++));
        Assert.False(steps.Run("display", () => calls++));
        Assert.Equal(1, calls);
        Assert.True(steps.HadError);
        Assert.False(steps.ScreensRestored);
    }
}
