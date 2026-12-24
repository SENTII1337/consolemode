using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>Session and desktop availability. Refreshed by WTS notifications, checked again before commands.</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsSession
{
    internal static readonly int Id = ReadSessionId();
    internal static readonly string UserSid = ReadSid();
    internal static string Suffix => SessionIdentity.Suffix(UserSid, Id);
    private static readonly object Gate = new();
    // Windows announces a lock, but not the end of a UAC prompt: keep checking until the desktop is back.
    private static readonly System.Threading.Timer Recheck = new(_ => Refresh());
    private static volatile bool _locked;
    private static volatile bool _interactive = ReadInteractive();
    internal static bool IsInteractive => _interactive;
    internal static event Action<bool>? Changed;

    internal static void Notify(uint reason)
    {
        bool changed;
        bool current;
        lock (Gate)
        {
            if (reason is 2 or 4 or 6 or 7) _locked = true;
            else if (reason is 1 or 3 or 5 or 8) _locked = false;
            changed = Update(out current);
        }
        if (changed) Changed?.Invoke(current);
    }

    internal static bool Refresh()
    {
        bool current;
        bool changed;
        lock (Gate) changed = Update(out current);
        if (changed) Changed?.Invoke(current);
        return current;
    }

    private static bool Update(out bool current)
    {
        current = ReadInteractive();
        var changed = current != _interactive;
        _interactive = current;
        Recheck.Change(current ? Timeout.Infinite : 1000, Timeout.Infinite);
        return changed;
    }

    private static int ReadSessionId() { using var process = Process.GetCurrentProcess(); return process.SessionId; }
    private static string ReadSid() { using var identity = WindowsIdentity.GetCurrent(); return identity.User?.Value
        ?? throw new InvalidOperationException("SID do usuário indisponível"); }

    private static bool ReadInteractive()
    {
        if (_locked) return false;
        var active = WTSGetActiveConsoleSessionId();
        if (active > int.MaxValue || active != unchecked((uint)Id)) return false;
        var desktop = OpenInputDesktop(0, false, 1); // DESKTOP_READOBJECTS
        if (desktop == 0) return false;
        try
        {
            var name = new StringBuilder(256);
            var unlocked = GetUserObjectInformation(desktop, 2, name, name.Capacity * 2, out _)
                && name.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase);
            return SessionIdentity.MayControl(Id, (int)active, unlocked);
        }
        finally { CloseDesktop(desktop); }
    }

    [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("user32.dll", SetLastError = true)] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder value, int length, out int needed);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
}
