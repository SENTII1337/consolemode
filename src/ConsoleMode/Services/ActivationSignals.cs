namespace ConsoleMode.Services;

// Priority for simultaneous requests while the first instance is still loading.
// A stop must win over a pending start before the TV or desktop is touched.
internal enum ActivationAction { Tray, Show, Menu, Start, Stop }

/// <summary>Open the existing named events before taking the instance mutex.
/// Auto-reset events retain a single request of each kind during initialization.</summary>
internal sealed class ActivationSignals : IDisposable
{
    internal const string StartArgument = "--start";
    internal const string StopArgument = "--stop";
    internal const string TrayArgument = "--tray";
    private readonly Dictionary<ActivationAction, EventWaitHandle> _events = [];
    private readonly List<RegisteredWaitHandle> _waits = [];
    private volatile bool _disposed;

    internal static ActivationAction Parse(IEnumerable<string> arguments)
    {
        var selected = ActivationAction.Tray;
        var tray = false;
        foreach (var argument in arguments)
        {
            if (string.Equals(argument, TrayArgument, StringComparison.OrdinalIgnoreCase)) { tray = true; continue; }
            var action = ProtocolService.ParseAction(argument) switch
            {
                ProtocolService.StopAction => ActivationAction.Stop,
                ProtocolService.StartAction => ActivationAction.Start,
                ProtocolService.MenuAction => ActivationAction.Menu,
                ProtocolService.ShowAction => ActivationAction.Show,
                _ when string.Equals(argument, StopArgument, StringComparison.OrdinalIgnoreCase) => ActivationAction.Stop,
                _ when string.Equals(argument, StartArgument, StringComparison.OrdinalIgnoreCase) => ActivationAction.Start,
                _ => ActivationAction.Tray
            };
            if (action > selected) selected = action;
        }
        return selected == ActivationAction.Tray && !tray ? ActivationAction.Show : selected;
    }

    internal static bool ShowOpening(ActivationAction action) => action is ActivationAction.Show or ActivationAction.Stop;

    internal static bool CanPreview(bool setupDone, bool hasMonitors, bool hasWarning) =>
        setupDone && hasMonitors && !hasWarning;

    internal ActivationSignals(string? prefix = null)
    {
        try
        {
            foreach (var action in Enum.GetValues<ActivationAction>())
            {
                if (action == ActivationAction.Tray) continue;
                _events[action] = prefix is null ? new(false, EventResetMode.AutoReset)
                    : new(false, EventResetMode.AutoReset, prefix + action);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Send(ActivationAction action)
    {
        if (_events.TryGetValue(action, out var signal)) signal.Set();
    }

    /// <summary>Consume requests made while settings and the recovery journal were loading.</summary>
    public ActivationAction TakeInitial(ActivationAction action)
    {
        foreach (var (candidate, signal) in _events)
            if (signal.WaitOne(0) && candidate > action) action = candidate;
        return action;
    }

    public void Listen(Action<ActivationAction> notify)
    {
        foreach (var (action, signal) in _events)
            _waits.Add(ThreadPool.RegisterWaitForSingleObject(signal, (_, _) =>
            {
                if (!_disposed) notify(action);
            }, null, Timeout.Infinite, executeOnlyOnce: false));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var wait in _waits) wait.Unregister(null);
        foreach (var signal in _events.Values) signal.Dispose();
    }
}
