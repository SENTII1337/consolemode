namespace ConsoleMode.Services;

internal readonly record struct AccessPad(ControllerPointerSample Pointer, bool Keyboard, bool Back,
    bool Up = false, bool Down = false, bool Left = false, bool Right = false);
internal readonly record struct AccessAction(double X, double Y, bool Click, bool Keyboard, bool Back,
    bool Up = false, bool Down = false, bool Left = false, bool Right = false);

/// <summary>Sign-in uses complete clicks and key taps, never drag or double-tap right-click gestures.</summary>
internal sealed class ControllerAccessGesture
{
    internal const long RepeatDelayMs = 420;
    internal const long RepeatIntervalMs = 130;

    private readonly ControllerPointerOwner _owner = new();
    private bool _click, _keyboard, _back, _up, _down, _left, _right;
    private long _nextUp, _nextDown, _nextLeft, _nextRight;
    private string? _source;

    internal AccessAction Update(IReadOnlyList<AccessPad> pads) => Update(pads, 0);

    internal AccessAction Update(IReadOnlyList<AccessPad> pads, long nowMs)
    {
        var selected = _owner.Select(pads.Select(p => p.Pointer with
            { A = p.Pointer.A || p.Keyboard || p.Back || p.Up || p.Down || p.Left || p.Right }).ToArray());
        if (selected.Source is null) { Reset(); return default; }
        var pad = pads.First(p => p.Pointer.Source == selected.Source);
        if (_source != selected.Source) { Reset(); _source = selected.Source; }
        var result = new AccessAction(
            pad.Pointer.LeftX, pad.Pointer.LeftY,
            pad.Pointer.A && !_click,
            pad.Keyboard && !_keyboard,
            pad.Back && !_back,
            Direction(pad.Up, ref _up, ref _nextUp, nowMs),
            Direction(pad.Down, ref _down, ref _nextDown, nowMs),
            Direction(pad.Left, ref _left, ref _nextLeft, nowMs),
            Direction(pad.Right, ref _right, ref _nextRight, nowMs));
        (_click, _keyboard, _back) = (pad.Pointer.A, pad.Keyboard, pad.Back);
        return result;
    }

    private void Reset()
    {
        _source = null;
        _click = _keyboard = _back = _up = _down = _left = _right = false;
        _nextUp = _nextDown = _nextLeft = _nextRight = 0;
    }

    private static bool Direction(bool pressed, ref bool held, ref long nextRepeat, long nowMs)
    {
        if (!pressed) { held = false; nextRepeat = 0; return false; }
        if (!held) { held = true; nextRepeat = nowMs + RepeatDelayMs; return true; }
        if (nowMs >= nextRepeat) { nextRepeat = nowMs + RepeatIntervalMs; return true; }
        return false;
    }
}

internal static class ControllerAccessPolicy
{
    internal readonly record struct Rectangle(int X, int Y, int Width, int Height);

    internal static Rectangle FitKeyboard(Rectangle keyboard, Rectangle screen)
    {
        if (screen.Width <= 0 || screen.Height <= 0) return keyboard;
        var width = Math.Min(Math.Max(1, keyboard.Width), Math.Max(1, screen.Width));
        var height = Math.Min(Math.Max(1, keyboard.Height), Math.Max(1, screen.Height));
        return new(Math.Clamp(keyboard.X, screen.X, screen.X + screen.Width - width),
            Math.Clamp(keyboard.Y, screen.Y, screen.Y + screen.Height - height), width, height);
    }

    internal static bool MaySend(string ownDesktop, string inputDesktop, bool system, bool activeConsole) =>
        system && activeConsole && ownDesktop.Equals("Winlogon", StringComparison.OrdinalIgnoreCase)
        && inputDesktop.Equals(ownDesktop, StringComparison.OrdinalIgnoreCase);

    internal static string Configuration(string? current, string name, bool enabled)
    {
        var items = (current ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => !item.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (enabled) items.Add(name);
        return string.Join(',', items);
    }
}
