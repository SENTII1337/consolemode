namespace ConsoleMode.Services;

internal enum SessionPhase { Desktop, Preparing, Confirming, Active, Restoring, Failed }
internal enum InterruptedSession { None, RollBack, Watch }

/// <summary>One writer under SessionOperations. RuntimeState.IsActive means
/// a desktop journal has been committed, even during preparation or rollback.</summary>
internal sealed class SessionLifecycle(Action<string>? log = null)
{
    internal SessionPhase Phase { get; private set; }

    /// <summary>A lock or UAC prompt can cut a start or a restore short: a start that never finished
    /// goes back to the desktop, a session whose restore was refused is watched again.</summary>
    internal static InterruptedSession AfterInterruption(bool changing, bool desktopChanged, bool consoleActive, bool watched) =>
        changing || !desktopChanged ? InterruptedSession.None
            : !consoleActive ? InterruptedSession.RollBack
            : watched ? InterruptedSession.None : InterruptedSession.Watch;

    internal void MoveTo(SessionPhase next)
    {
        var allowed = (Phase, next) switch
        {
            (SessionPhase.Desktop or SessionPhase.Failed, SessionPhase.Preparing) => true,
            (SessionPhase.Preparing, SessionPhase.Confirming) => true,
            (SessionPhase.Preparing or SessionPhase.Confirming, SessionPhase.Active) => true,
            (SessionPhase.Preparing or SessionPhase.Confirming or SessionPhase.Restoring, SessionPhase.Failed) => true,
            (SessionPhase.Desktop or SessionPhase.Active or SessionPhase.Failed, SessionPhase.Restoring) => true,
            (SessionPhase.Restoring, SessionPhase.Desktop) => true,
            _ => false
        };
        if (!allowed) throw new InvalidOperationException($"Transição de sessão inválida: {Phase} → {next}");
        var previous = Phase;
        Phase = next;
        log?.Invoke($"evento=sessao anterior={previous} fase={next}");
    }
}
