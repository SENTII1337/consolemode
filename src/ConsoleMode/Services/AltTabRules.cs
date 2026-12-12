namespace ConsoleMode.Services;

/// <summary>Identity of a window card when the list was captured. A title can
/// change normally, but the close prompt must still describe the document.</summary>
public sealed record SwitchWindow(nint Handle, string Title, string ProcessName, string? ExePath,
    uint ProcessId, uint ThreadId, long Created, string ClassName)
{
    public bool Matches(SwitchWindow? current, bool closing = false) =>
        current is not null && Handle != 0 && ProcessId > 0 && ThreadId > 0 && Created > 0
        && Handle == current.Handle && ProcessId == current.ProcessId && ThreadId == current.ThreadId
        && Created == current.Created && ClassName.Length > 0 && ClassName == current.ClassName
        && (!closing || Title == current.Title);
}

/// <summary>What the window switcher needs to know about a top-level window to decide if it is listed.</summary>
public readonly record struct WindowFacts(
    string Title, string ClassName, bool Visible, bool Cloaked, bool HasOwner,
    bool IsToolWindow, bool IsAppWindow, bool IsOwnProcess);

/// <summary>
/// Pure rules of the in-menu window switcher (the "Alt + Tab" of the session menu), the same ones
/// Windows applies to its own: visible, not cloaked (a suspended UWP app), titled, and neither a
/// tool window nor an owned dialog unless it says it is an app window. Kept apart so it is tested.
/// </summary>
public static class AltTabRules
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow"
    };

    public static bool ShouldList(WindowFacts window)
    {
        if (!window.Visible || window.Cloaked || window.IsOwnProcess) return false;
        if (string.IsNullOrWhiteSpace(window.Title)) return false;
        if (ShellClasses.Contains(window.ClassName)) return false;
        if (window.IsAppWindow) return true;
        return !window.IsToolWindow && !window.HasOwner;
    }

    /// <summary>"chrome.exe" → "Chrome"; empty when there is no name.</summary>
    public static string ProcessDisplayName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return "";
        var name = processName.Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name.Length == 0 ? "" : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
