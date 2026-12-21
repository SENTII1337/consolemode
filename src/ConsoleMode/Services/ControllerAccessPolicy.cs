namespace ConsoleMode.Services;

internal readonly record struct AccessPad(ControllerPointerSample Pointer, bool Keyboard, bool Back,
    bool Up = false, bool Down = false, bool Left = false, bool Right = false);
internal readonly record struct AccessAction(double X, double Y, bool Click, bool Keyboard, bool Back,
    bool Up = false, bool Down = false, bool Left = false, bool Right = false);

/// <summary>Sign-in uses complete clicks and key taps, never drag or double-tap right-click gestures.</summary>
internal sealed class ControllerAccessGesture
{
    private readonly ControllerPointerOwner _owner = new();
    private readonly List<ControllerPointerSample> _pointers = new(8);
    private bool _click, _keyboard, _back;
    private string? _source;

    internal AccessAction Update(IReadOnlyList<AccessPad> pads)
    {
        _pointers.Clear();
        for (var i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            _pointers.Add(pad.Pointer with
                { A = pad.Pointer.A || pad.Keyboard || pad.Back || pad.Up || pad.Down || pad.Left || pad.Right });
        }
        var selected = _owner.Select(_pointers);
        if (selected.Source is null) { Reset(); return default; }
        for (var i = 0; i < pads.Count; i++)
            if (pads[i].Pointer.Source == selected.Source) return Read(pads[i], selected.Source);
        throw new InvalidOperationException(); // The selected source came from the same immutable sample.
    }

    private AccessAction Read(AccessPad pad, string source)
    {
        if (_source != source) { Reset(); _source = source; }
        var result = new AccessAction(
            pad.Pointer.LeftX, pad.Pointer.LeftY,
            pad.Pointer.A && !_click,
            pad.Keyboard && !_keyboard,
            pad.Back && !_back,
            pad.Up, pad.Down, pad.Left, pad.Right);
        (_click, _keyboard, _back) = (pad.Pointer.A, pad.Keyboard, pad.Back);
        return result;
    }

    private void Reset()
    {
        _source = null;
        _click = _keyboard = _back = false;
    }
}

internal static class ControllerAccessPolicy
{
    internal readonly record struct Rectangle(int X, int Y, int Width, int Height);

    // Native OSK has no gamepad selection grid. A held D-pad moves the pointer
    // continuously through the same time-based motion as the stick, with no key-repeat gaps.
    internal static (double X, double Y) PointerAxes(AccessAction action)
    {
        var dx = (action.Right ? 1 : 0) - (action.Left ? 1 : 0);
        var dy = (action.Up ? 1 : 0) - (action.Down ? 1 : 0);
        var magnitude = Math.Sqrt(dx * dx + dy * dy);
        if (magnitude > 0) return (.8 * dx / magnitude, .8 * dy / magnitude);
        return (action.Left || action.Right ? 0 : action.X, action.Up || action.Down ? 0 : action.Y);
    }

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
