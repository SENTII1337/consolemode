using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Outside a session a live primary can be the target. During a session
/// it can host the recovery menu, but never inherit another display's settings.</summary>
internal sealed record SessionMenuTarget(MonitorInfo? Display, ScreenRect? Bounds)
{
    // A 600 x 960 logical side panel. Scale with the TV, including non-primary and portrait displays.
    internal static ScreenRect PanelBounds(ScreenRect display)
    {
        var scale = Math.Min(display.Width / 660d, display.Height / 1080d);
        var width = Math.Max(1, (int)Math.Round(600 * scale));
        var height = Math.Max(1, (int)Math.Round(960 * scale));
        return new ScreenRect
        {
            X = display.X + (int)Math.Round(30 * scale), Y = display.Y + (display.Height - height) / 2,
            Width = width, Height = height
        };
    }

    internal static readonly SessionMenuTarget Unavailable = new(null, null);

    internal static async Task<SessionMenuTarget?> CheckDisconnectAsync(Func<Task<SessionMenuTarget>> read,
        Func<int, CancellationToken, Task> delay, CancellationToken token)
    {
        await delay(5000, token);
        if (await read() is not { Display: null, Bounds: not null }) return null;
        await delay(3000, token);
        var target = await read();
        token.ThrowIfCancellationRequested();
        return target is { Display: null, Bounds: not null } ? target : null;
    }

    internal static SessionMenuTarget Select(IReadOnlyList<MonitorInfo> screens, string id, bool preview,
        Func<string, ScreenRect?> bounds)
    {
        var selected = GameScreenReadiness.Unique(screens, id);
        if (selected is not null && string.Equals(selected.StableId, id, StringComparison.OrdinalIgnoreCase)
            && GameScreenReadiness.VerifiedBounds(selected, bounds) is { } own)
            return new(selected, own);

        MonitorInfo? primary = null;
        foreach (var screen in screens)
        {
            if (!screen.IsActive || !screen.IsPrimary) continue;
            if (primary is not null) return Unavailable;
            primary = screen;
        }
        if (primary is null || primary == selected || GameScreenReadiness.Unique(screens, primary.StableId) != primary
            || GameScreenReadiness.VerifiedBounds(primary, bounds) is not { } fallback) return Unavailable;
        return new(preview ? primary : null, fallback);
    }
}

/// <summary>One pending menu request on the UI thread. A second overlay press cancels
/// it, repeated Home requests share the first opening, and changing menus supersedes it.</summary>
internal sealed class SessionMenuLookup
{
    private object? _pending;
    private bool _home;

    internal void Cancel() => _pending = null;

    internal Task<SessionMenuTarget?> ToggleAsync(Func<Task<SessionMenuTarget>> read,
        TimeSpan timeout, Action<Exception> report) => ReadAsync(false, read, timeout, report);

    internal Task<SessionMenuTarget?> ShowHomeAsync(Func<Task<SessionMenuTarget>> read,
        TimeSpan timeout, Action<Exception> report) => ReadAsync(true, read, timeout, report);

    private async Task<SessionMenuTarget?> ReadAsync(bool home, Func<Task<SessionMenuTarget>> read,
        TimeSpan timeout, Action<Exception> report)
    {
        if (_pending is not null && _home == home)
        {
            if (!home) Cancel();
            return null;
        }
        var request = _pending = new object();
        _home = home;
        SessionMenuTarget target;
        try { target = await read().WaitAsync(timeout); }
        catch (Exception ex)
        {
            if (_pending != request) return null;
            report(ex);
            target = SessionMenuTarget.Unavailable;
        }
        if (_pending != request) return null;
        _pending = null;
        return target;
    }
}
