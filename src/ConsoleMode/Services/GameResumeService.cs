using System.Diagnostics;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>Remembers the game below our menu; it never changes the desktop or polls for focus.</summary>
public sealed class GameResumeService
{
    private ResumeWindowIdentity? _target;

    public bool CanResume => ResolveTarget() is not null;

    public void Clear() => _target = null;

    // A running overlay process is not evidence that it is currently on screen.
    internal static bool SteamOverlayInFront() =>
        GameResumeRules.IsSteamOverlay(ReadWindow(NativeWindows.GetForegroundWindow())?.ProcessName);

    public void Capture(bool sessionActive)
    {
        if (!sessionActive) { Clear(); return; }
        var foreground = NativeWindows.GetForegroundWindow();
        if (foreground != 0)
        {
            NativeWindows.GetWindowThreadProcessId(foreground, out var owner);
            if (owner == Environment.ProcessId && CanResume) return;
        }
        Clear();
        if (ReadWindow(foreground) is not { } previous || GameResumeRules.IsSteamOverlay(previous.ProcessName)) return;
        var launcher = GameResumeRules.IsRockstarLauncher(previous.ProcessName);
        if (!launcher && (WindowSwitcher.Read(foreground) is not { } candidate || candidate.ProcessId != previous.ProcessId))
            return;

        var candidates = new List<ResumeWindowIdentity> { previous };
        // A Rockstar launcher may still be in front while the real game is already available.
        if (launcher)
        {
            try
            {
                foreach (var handle in LaunchService.GetProcessWindows("RDR2"))
                    if (ReadWindow(handle) is { } game) candidates.Add(game);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                AppLog.Write($"Menu Console Mode: janela do RDR2 indisponível ({ex.GetType().Name})");
            }
        }
        _target = GameResumeRules.Select(candidates, foreground, (uint)Environment.ProcessId);
    }

    public bool TryResume()
    {
        if (!Native.WindowsSession.Refresh()) return false;
        if (ResolveTarget() is not { } target) return false;
        WindowSwitcher.Activate(target.Handle);
        // Full-screen games can replace the HWND during activation itself.
        var foreground = ReadWindow(NativeWindows.GetForegroundWindow());
        var activated = foreground is { } current && GameResumeRules.IsSameProcess(target, current);
        if (activated) _target = foreground;
        AppLog.Write($"Menu Console Mode: voltar ao jogo ({target.ProcessName}), primeiro plano={activated}");
        return activated;
    }

    private ResumeWindowIdentity? ResolveTarget()
    {
        if (_target is not { } saved) return null;
        if (ReadWindow(saved.Handle) is { } current && GameResumeRules.IsSameWindow(saved, current))
            return current;

        // Reacquire only a window belonging to that exact process instance, never a new game
        // with a recycled PID/handle or a Rockstar launcher that inherited its foreground.
        foreach (var window in NativeWindows.GetAllVisibleWindows().OrderByDescending(w => w.Area))
        {
            NativeWindows.GetWindowThreadProcessId(window.Handle, out var pid);
            if (pid != saved.ProcessId || ReadWindow(window.Handle) is not { } candidate
                || !GameResumeRules.IsSameProcess(saved, candidate)) continue;
            _target = candidate;
            return candidate;
        }
        Clear();
        return null;
    }

    private static ResumeWindowIdentity? ReadWindow(nint handle)
    {
        try
        {
            if (handle == 0 || !NativeWindows.IsWindow(handle) || !NativeWindows.IsWindowVisible(handle)) return null;
            NativeWindows.GetWindowThreadProcessId(handle, out var pid);
            if (pid == 0 || pid == Environment.ProcessId) return null;
            using var process = Process.GetProcessById((int)pid);
            if (process.HasExited || process.SessionId != ProcessCatalog.SessionId) return null;
            return new(handle, pid, process.StartTime.ToUniversalTime().Ticks, process.ProcessName);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
