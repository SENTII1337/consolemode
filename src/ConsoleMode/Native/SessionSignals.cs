using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>Listen for device and power changes. Register the hotkey only during a session or recovery.
/// No keyboard polling. A conflicting shortcut remains with its original owner.</summary>
[SupportedOSPlatform("windows")]
internal sealed class SessionSignals : IDisposable
{
    private const int RestoreId = 0x434d;
    private const uint HotKey = 0x312, DisplayChange = 0x7e, PowerBroadcast = 0x218;
    private readonly nint _window;
    private readonly WindowCallback _callback;
    private readonly Action _restore;
    private readonly Action _displayChanged;
    private readonly Action<bool> _devicesChanged;
    private bool _attached;
    private bool _sessionNotifications;
    private System.Threading.Timer? _sessionFallback;

    internal bool ShortcutRegistered { get; private set; }

    internal SessionSignals(nint window, Action restore, Action displayChanged, Action<bool> devicesChanged)
    {
        _window = window;
        _restore = restore;
        _displayChanged = displayChanged;
        _devicesChanged = devicesChanged;
        _callback = ProcessMessage;
        _attached = SetWindowSubclass(window, _callback, RestoreId, 0);
        _sessionNotifications = _attached && WTSRegisterSessionNotification(window, 0);
        if (!_sessionNotifications)
        {
            AppLog.Write("Sessão: avisos de bloqueio indisponíveis");
            _sessionFallback = new System.Threading.Timer(_ => WindowsSession.Refresh(), null, 1000, 1000);
        }
        WindowsSession.Refresh();
    }

    internal void WatchRestore(bool enable)
    {
        if (!_attached || enable == ShortcutRegistered) return;
        if (!enable)
        {
            UnregisterHotKey(_window, RestoreId);
            ShortcutRegistered = false;
            return;
        }
        // Ctrl + Alt + Shift + R. MOD_NOREPEAT protects a new session from a held key.
        ShortcutRegistered = _attached && RegisterHotKey(_window, RestoreId, 0x4007, 0x52);
        if (!ShortcutRegistered) AppLog.Write("Sessão: atalho de emergência indisponível");
    }

    private nint ProcessMessage(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        try
        {
            if (_attached && message == 0x2B1 && (int)lParam == WindowsSession.Id)
                WindowsSession.Notify((uint)wParam); // WM_WTSSESSION_CHANGE
            if (message == PowerBroadcast || message == 0x1C) WindowsSession.Refresh();
            if (ShortcutRegistered && message == HotKey && wParam == RestoreId && WindowsSession.Refresh())
            {
                _restore();
                return 0;
            }
            var resume = message == PowerBroadcast && wParam is 7 or 18;
            if (WindowsSession.IsInteractive && _attached && (resume || message == 0x219 && wParam is 7 or 0x8000 or 0x8004))
                _devicesChanged(resume); // WM_DEVICECHANGE
            if (WindowsSession.IsInteractive && _attached && (message == DisplayChange || resume)) _displayChanged();
        }
        catch (Exception ex) { AppLog.Write($"Sessão: falha ao receber evento ({ex.GetType().Name})"); }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    public void Dispose()
    {
        _sessionFallback?.Dispose();
        _sessionFallback = null;
        if (!_attached) return;
        _attached = false;
        if (_sessionNotifications) WTSUnRegisterSessionNotification(_window);
        if (ShortcutRegistered) UnregisterHotKey(_window, RestoreId);
        ShortcutRegistered = false;
        RemoveWindowSubclass(_window, _callback, RestoreId);
    }

    [DllImport("wtsapi32.dll")] private static extern bool WTSRegisterSessionNotification(nint window, uint flags);
    [DllImport("wtsapi32.dll")] private static extern bool WTSUnRegisterSessionNotification(nint window);

    private delegate nint WindowCallback(nint hwnd, uint msg, nuint wParam, nint lParam, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint hwnd, WindowCallback callback, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint hwnd, WindowCallback callback, nuint id);
    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wParam, nint lParam);
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
}
