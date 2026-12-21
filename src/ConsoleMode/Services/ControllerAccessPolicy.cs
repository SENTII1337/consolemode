namespace ConsoleMode.Services;

internal readonly record struct AccessPad(ControllerPointerSample Pointer, bool Keyboard, bool Back);
internal readonly record struct AccessAction(double X, double Y, bool Click, bool Keyboard, bool Back);

/// <summary>Sign-in uses complete clicks, never drag or double-tap right-click gestures.</summary>
internal sealed class ControllerAccessGesture
{
    private readonly ControllerPointerOwner _owner = new();
    private bool _click, _keyboard, _back;
    private string? _source;

    internal AccessAction Update(IReadOnlyList<AccessPad> pads)
    {
        var selected = _owner.Select(pads.Select(p => p.Pointer with { A = p.Pointer.A || p.Keyboard || p.Back }).ToArray());
        if (selected.Source is null) { _source = null; _click = _keyboard = _back = false; return default; }
        var pad = pads.First(p => p.Pointer.Source == selected.Source);
        if (_source != selected.Source) { _source = selected.Source; _click = _keyboard = _back = false; }
        var result = new AccessAction(pad.Pointer.LeftX, pad.Pointer.LeftY, pad.Pointer.A && !_click,
            pad.Keyboard && !_keyboard, pad.Back && !_back);
        (_click, _keyboard, _back) = (pad.Pointer.A, pad.Keyboard, pad.Back);
        return result;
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
