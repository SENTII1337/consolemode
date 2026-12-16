namespace ConsoleMode.Services;

internal enum SessionPhase { Desktop, Preparing, Confirming, Active, Restoring, Failed }

/// <summary>One writer under SessionOperations. RuntimeState.IsActive means
/// a desktop journal has been committed, even during preparation or rollback.</summary>
internal sealed class SessionLifecycle(Action<string>? log = null)
{
    internal SessionPhase Phase { get; private set; }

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
