using System.Diagnostics;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>Remembers the game below our menu; it never changes the desktop or polls for focus.</summary>
public sealed class GameResumeService
{
    private ResumeWindowIdentity? _target;

    public bool CanResume => ResolveTarget() is not null;

    public void Clear() => _target = null;

    public void Capture(bool sessionActive)
    {
        if (!sessionActive) { Clear(); return; }
        var foreground = NativeWindows.GetForegroundWindow();
        var candidates = new List<ResumeWindowIdentity>();
        // A Rockstar launcher may still be in front while the real game is already available.
        try
        {
            foreach (var handle in LaunchService.GetProcessWindows("RDR2"))
                if (ReadWindow(handle) is { } game) candidates.Add(game);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            AppLog.Write($"Menu Console Mode: janela do RDR2 indisponível: {ex.Message}");
        }
        if (WindowSwitcher.Read(foreground) is { } candidate && ReadWindow(foreground) is { } previous
            && candidate.ProcessId == previous.ProcessId)
            candidates.Add(previous);

        if (GameResumeRules.Select(candidates, foreground, (uint)Environment.ProcessId) is { } selected)
            _target = selected;
        else if (!CanResume)
            Clear(); // Repeated PS over our own menu keeps the still-valid previous game.
    }

    public bool TryResume()
    {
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
            if (process.HasExited) return null;
            return new(handle, pid, process.StartTime.ToUniversalTime().Ticks, process.ProcessName);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
