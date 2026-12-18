namespace ConsoleMode.Services;

/// <summary>What a controller shortcut does.</summary>
public enum ShortcutSlot
{
    /// <summary>Idle in the tray: enter console mode.</summary>
    Home,
    /// <summary>In a session: open the menu over the game.</summary>
    Menu,
    /// <summary>In a session: go back to the PC (restore the desk).</summary>
    Exit,
    /// <summary>Anytime: Windows' Task View (Win + Tab), driven with the controller while it is open.</summary>
    TaskView
}

/// <summary>
/// Pure rules for the shortcuts the user picks: which buttons are allowed, what a combo is
/// called, which two shortcuts collide and how a "press the buttons you want" capture ends.
/// Buttons are XInput bits (Sony pads are translated to the same bits), 0 = not set.
/// </summary>
public static class ControllerShortcuts
{
    public const ushort Guide = 0x0400;
    public const ushort Start = 0x0010;
    public const ushort Back = 0x0020;
    public const ushort A = 0x1000;
    public const ushort B = 0x2000;
    public const ushort X = 0x4000;
    public const ushort Y = 0x8000;

    /// <summary>
    /// Buttons a shortcut can use: the ones every pad reports, on XInput and on Sony HID alike.
    /// The D-pad is left out because a Sony pad's left stick also sets those bits.
    /// </summary>
    public const ushort Allowed = Guide | Start | Back | A | B | X | Y;

    public static readonly ShortcutSlot[] Slots = [ShortcutSlot.Home, ShortcutSlot.Menu, ShortcutSlot.Exit, ShortcutSlot.TaskView];

    public const int MenuHoldSeconds = 1;

    public static bool OfferMenu(int savedMenu, bool offered, bool requiresReview) =>
        savedMenu == 0 && !offered && !requiresReview;

    /// <summary>The combination offered in the editor. Only fresh installs default to Menu.</summary>
    public static ushort Suggested(ShortcutSlot slot) => slot switch
    {
        ShortcutSlot.Home => Guide,
        ShortcutSlot.Menu => Back | Y,
        ShortcutSlot.TaskView => Back | X,
        _ => Start | Back
    };

    /// <summary>Config value to a valid mask: unknown bits are dropped, junk becomes "not set".</summary>
    public static ushort Sanitize(int raw) => raw is < 0 or > ushort.MaxValue ? (ushort)0 : (ushort)(raw & Allowed);

    public static int ButtonCount(ushort mask) => System.Numerics.BitOperations.PopCount(mask);

    /// <summary>Whether any one device holds the full combo.</summary>
    public static bool IsHeldOnAnyDevice(ushort mask, IEnumerable<ushort> deviceStates) =>
        mask != 0 && deviceStates.Any(buttons => (buttons & mask) == mask);

    /// <summary>Hot-path overload: iterates the dictionary without allocating a snapshot or enumerator.</summary>
    public static bool IsHeldOnAnyDevice(ushort mask, Dictionary<string, ushort> deviceStates)
    {
        if (mask == 0) return false;
        foreach (var buttons in deviceStates.Values)
            if ((buttons & mask) == mask) return true;
        return false;
    }

    /// <summary>
    /// A combo of two or more buttons, or the Guide button alone. A single face button would
    /// fire in the middle of any game.
    /// </summary>
    public static bool IsAcceptable(ushort mask) =>
        mask != 0 && (mask & ~Allowed) == 0 && ((mask & Guide) != 0 || ButtonCount(mask) >= 2);

    /// <summary>Two combos collide when one is the other or contains it: both would fire together.</summary>
    public static bool Overlaps(ushort a, ushort b)
    {
        if (a == 0 || b == 0) return false;
        var both = a & b;
        return both == a || both == b;
    }

    /// <summary>The other shortcut that <paramref name="mask"/> would collide with, if any.</summary>
    /// <param name="current">Saved masks indexed by <see cref="ShortcutSlot"/>.</param>
    public static ShortcutSlot? FindConflict(ShortcutSlot slot, ushort mask, IReadOnlyList<ushort> current)
    {
        foreach (var other in Slots)
        {
            if (other != slot && Overlaps(mask, current[(int)other])) return other;
        }
        return null;
    }

    internal readonly record struct Issue(ShortcutSlot Slot, ShortcutSlot? Conflict);

    /// <summary>A hand-edited file can give one chord several jobs. Keep the
    /// first accepted binding and explain each skipped one in diagnostics.</summary>
    internal static Issue[] Load(IReadOnlyList<int> saved, ushort[] accepted)
    {
        Array.Clear(accepted);
        var issues = new List<Issue>();
        foreach (var slot in Slots)
        {
            var raw = saved[(int)slot];
            if (raw == 0) continue;
            var mask = Sanitize(raw);
            if (!IsAcceptable(mask)) issues.Add(new(slot, null));
            else if (FindConflict(slot, mask, accepted) is { } conflict) issues.Add(new(slot, conflict));
            else accepted[(int)slot] = mask;
        }
        return [.. issues];
    }

    /// <summary>"Select + Y" on an Xbox pad, "Create + △" on a PlayStation one; "" when not set.</summary>
    public static string Format(ushort mask, bool playStation)
    {
        var parts = new List<string>();
        void Add(ushort bit, string xbox, string sony)
        {
            if ((mask & bit) != 0) parts.Add(playStation ? sony : xbox);
        }
        Add(Guide, "Xbox", "PS");
        Add(Back, "Select", "Create");
        Add(Start, "Start", "Options");
        Add(A, "A", "✕");
        Add(B, "B", "○");
        Add(X, "X", "□");
        Add(Y, "Y", "△");
        return string.Join(" + ", parts);
    }
}

/// <summary>
/// Captures one device's buttons until that device is released, then reports the combo.
/// Each device arms independently after a neutral poll, so an unrelated held pad cannot delay
/// capture and inputs from different devices are never combined.
/// </summary>
public sealed class ShortcutCapture
{
    private readonly HashSet<string> _releasedSinceStart = new(StringComparer.OrdinalIgnoreCase);
    private string? _capturingDevice;
    private ushort _seen;

    /// <summary>The current allowed buttons on the device being captured.</summary>
    public ushort CurrentHeld { get; private set; }

    /// <summary>Feed one poll of device IDs and states; returns the combo on release/disconnect.</summary>
    public ushort? Feed(IReadOnlyDictionary<string, ushort> devices)
    {
        var previous = CurrentHeld;
        CurrentHeld = 0;
        foreach (var id in _releasedSinceStart.Where(id => !devices.ContainsKey(id)).ToArray())
            _releasedSinceStart.Remove(id);

        foreach (var (id, buttons) in devices)
            if ((buttons & ControllerShortcuts.Allowed) == 0) _releasedSinceStart.Add(id);

        // Steam Input can expose a partial XInput mirror before the native HID chord arrives.
        // Switch only to a complete superset on a single armed pad. Never OR two sources.
        if (!ControllerShortcuts.IsAcceptable(_seen))
        {
            foreach (var (id, buttons) in devices.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!_releasedSinceStart.Contains(id)) continue;
                var held = (ushort)(buttons & ControllerShortcuts.Allowed);
                if (held == 0) continue;
                if (_capturingDevice is null) _capturingDevice = id;
                if (!ControllerShortcuts.IsAcceptable(held) || (held & _seen) != _seen) continue;
                _capturingDevice = id;
                _seen = held;
                break;
            }
        }

        if (_capturingDevice is null) return null;
        CurrentHeld = (ushort)(devices.GetValueOrDefault(_capturingDevice) & ControllerShortcuts.Allowed);
        if (previous != CurrentHeld && ShortcutDiagnostics.Enabled)
            ShortcutDiagnostics.Record("captura", _capturingDevice, CurrentHeld,
                CurrentHeld == 0 ? "liberado" : ControllerShortcuts.IsAcceptable(CurrentHeld) ? "válido" : "combinação incompleta");
        if (CurrentHeld != 0)
        {
            // Only a simultaneous combination counts. Releasing in stages keeps its peak.
            if (ControllerShortcuts.ButtonCount(CurrentHeld) > ControllerShortcuts.ButtonCount(_seen))
                _seen = CurrentHeld;
            return null;
        }
        _capturingDevice = null;
        var result = _seen;
        _seen = 0;
        return result == 0 ? null : result;
    }
}

/// <summary>In a session menu, defer only the face buttons that can start a shortcut.
/// A tap is delivered on release. Once a single device reports the entire chord, none
/// of its face buttons should also trigger menu navigation, even on a partial release.</summary>
internal sealed class ShortcutNavigation
{
    private const ushort Faces = ControllerShortcuts.A | ControllerShortcuts.B | ControllerShortcuts.X | ControllerShortcuts.Y;
    private readonly ushort[] _chords;
    private readonly ushort _deferred;
    private ushort _used, _previous, _pending;

    internal ShortcutNavigation(ushort[] shortcuts)
    {
        _chords = shortcuts.Where(mask => (mask & Faces) != 0 && ControllerShortcuts.IsAcceptable(mask)).ToArray();
        foreach (var mask in _chords)
        {
            _deferred |= (ushort)(mask & Faces);
            NeedsGuide |= (mask & ControllerShortcuts.Guide) != 0;
        }
    }

    internal bool NeedsGuide { get; }

    // Called once per device, before merging the inputs used for ordinary navigation.
    internal void Observe(ushort buttons)
    {
        if ((buttons & _deferred) == 0) return;
        foreach (var mask in _chords)
            if ((buttons & mask) == mask) _used |= mask;
    }

    internal ushort Read(ushort buttons, bool primed)
    {
        var held = buttons & Faces;
        var taps = primed ? _pending & ~held & ~_used : 0;
        var pressed = held & ~_previous;
        _pending = primed ? (ushort)((_pending & held | pressed) & _deferred & ~_used) : (ushort)0;
        _previous = (ushort)held;
        _used = 0;
        return (ushort)((held & ~_deferred) | taps);
    }
}
