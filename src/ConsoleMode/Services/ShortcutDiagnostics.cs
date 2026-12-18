namespace ConsoleMode.Services;

/// <summary>Only transitions of shortcut bits, never raw packets, stick values or hardware paths.
/// The controller test enables it temporarily. The environment switch covers capture and gameplay.</summary>
internal static class ShortcutDiagnostics
{
    private static readonly bool Trace = Environment.GetEnvironmentVariable("CONSOLEMODE_CONTROLLER_TRACE") == "1";
    internal static volatile bool Testing = false;
    internal static bool Enabled => Trace || Testing;

    internal static string Source(string id)
    {
        if (id.StartsWith("xinput:", StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(id.AsSpan(7), out var slot) && slot < 4) return $"XInput {slot + 1}";
        if (id.StartsWith("sony:", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("home:", StringComparison.OrdinalIgnoreCase)) id = id[5..];
        return $"HID #{StringComparer.OrdinalIgnoreCase.GetHashCode(id):X8}";
    }

    internal static string Bits(ushort buttons, bool sony)
    {
        var filtered = (ushort)(buttons & ControllerShortcuts.Allowed);
        var chord = ControllerShortcuts.Format(filtered, sony);
        return $"0x{filtered:X4} · {(chord.Length > 0 ? chord : "—")}";
    }

    internal static void Record(string stage, string device, ushort buttons, string reason)
    {
        if (!Enabled) return;
        AppLog.Write($"Controle: {stage}, fonte={Source(device)}, máscara=0x{buttons & ControllerShortcuts.Allowed:X4}, {reason}");
    }
}

/// <summary>Short-lived, per-device observations made only while Test controller is open.
/// "Not seen yet" describes this test, never a conclusion about hardware support.</summary>
internal sealed class ShortcutObservations
{
    private readonly Dictionary<string, ushort> _last = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _present = new(StringComparer.OrdinalIgnoreCase);

    internal bool Observe(string id, ushort buttons)
    {
        _present.Add(id);
        var mask = (ushort)(buttons & ControllerShortcuts.Allowed);
        if (!_last.TryGetValue(id, out var previous) || previous != mask)
        {
            _last[id] = mask;
            if ((mask & ControllerShortcuts.Back) != 0) _seen.Add(id);
            if (ShortcutDiagnostics.Enabled && id.StartsWith("xinput:", StringComparison.OrdinalIgnoreCase))
                ShortcutDiagnostics.Record("teste", id, mask, (mask & ControllerShortcuts.Back) != 0
                    ? "Select recebido" : "sem Select nesta amostra");
        }
        return _seen.Contains(id);
    }

    internal string Describe(string id, ushort buttons, bool sony) =>
        LocalizationService.Get(Observe(id, buttons) ? "ControllerCreateSeen" : "ControllerCreateNotSeen", sony ? "Create" : "Select");

    internal void EndSample()
    {
        if (_last.Count != _present.Count)
            foreach (var id in _last.Keys.Where(k => !_present.Contains(k)).ToArray())
            {
                _last.Remove(id);
                _seen.Remove(id);
            }
        _present.Clear();
    }
}
