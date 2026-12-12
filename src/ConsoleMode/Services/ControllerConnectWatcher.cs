using Microsoft.UI.Dispatching;
using ConsoleMode.Native;
using Windows.Gaming.Input;

namespace ConsoleMode.Services;

/// <summary>
/// "Enter console mode when a controller connects" (issue #29). Fires only while the app sits
/// in the tray: a pad plugged in with the window open is someone using the PC, not the couch.
/// Grace periods keep it quiet right after startup (pads already connected report themselves)
/// and right after a session ends (wireless pads reconnect on their own).
/// </summary>
public sealed class ControllerConnectWatcher : IDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private DateTime _quietUntil = DateTime.MinValue;
    private volatile bool _disposed;

    /// <summary>Should we act right now? (setting on, window hidden, no session.)</summary>
    public Func<bool>? CanTrigger { get; set; }

    public event Action? Connected;

    /// <summary>Any pad added or removed, no conditions; for UI that shows what's plugged in.</summary>
    public event Action? PresenceChanged;

    public ControllerConnectWatcher(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        try
        {
            RawGameController.RawGameControllerAdded += OnAdded;
            RawGameController.RawGameControllerRemoved += OnRemoved;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Controles: sem aviso de conexão: {ex.Message}");
        }
    }

    /// <summary>Call when a session ends, so the pad waking up doesn't start another one.</summary>
    public void QuietFor(TimeSpan span) => _quietUntil = DateTime.UtcNow + span;

    /// <summary>
    /// Raised on a Windows.Gaming.Input thread. CanTrigger reads the window (AppWindow), which only the UI thread may
    /// touch (it threw RPC_E_WRONG_THREAD, issue #217), so the decision is made there.
    /// </summary>
    private void OnAdded(object? sender, RawGameController controller)
    {
        if (_disposed) return;
        HidDevices.Inventory.Invalidate();
        var now = DateTime.UtcNow;
        var name = SafeName(controller);
        _dispatcher.TryEnqueue(() =>
        {
            if (_disposed) return;
            bool can;
            try { can = CanTrigger?.Invoke() ?? false; }
            catch (Exception ex)
            {
                AppLog.Write($"Controles: não deu para ver se a sessão deve começar: {ex.Message}");
                can = false;
            }
            var trigger = ControllerConnectPolicy.ShouldTrigger(now, _startedAt, _quietUntil, can);
            AppLog.Write($"Controle conectado: {name}, início automático {(trigger ? "sim" : "não")}");
            PresenceChanged?.Invoke();
            if (trigger) Connected?.Invoke();
        });
    }

    private void OnRemoved(object? sender, RawGameController controller)
    {
        if (_disposed) return;
        HidDevices.Inventory.Invalidate();
        AppLog.Write($"Controle desconectado: {SafeName(controller)}");
        _dispatcher.TryEnqueue(() => { if (!_disposed) PresenceChanged?.Invoke(); });
    }

    private static string SafeName(RawGameController controller)
    {
        try { return controller.DisplayName; }
        catch { return "desconhecido"; } // It may already have disconnected.
    }

    public void Dispose()
    {
        _disposed = true;
        try
        {
            RawGameController.RawGameControllerAdded -= OnAdded;
            RawGameController.RawGameControllerRemoved -= OnRemoved;
        }
        catch { /* ignore */ }
    }
}
