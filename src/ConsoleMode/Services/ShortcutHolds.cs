namespace ConsoleMode.Services;

/// <summary>One reusable, per-device sample for all global shortcuts. A hold must be
/// completed by the same device, even when two pads have the same buttons down.</summary>
internal sealed class ShortcutHolds
{
    private static readonly string[] Slots = ["xinput:0", "xinput:1", "xinput:2", "xinput:3"];
    private readonly record struct Sample(string Device, ushort Buttons, ushort Unreleased);
    private List<Sample> _devices = new(8);
    private List<Sample> _previous = new(8);
    private readonly Hold[] _holds = new Hold[ControllerShortcuts.Slots.Length];

    private struct Hold
    {
        public ushort Mask;
        public long Duration;
        public string? Device;
        public long Since;
        public bool WaitForRelease;
    }

    public bool Enabled { get; private set; }
    public bool NeedsHomeReader { get; private set; }

    public void Configure(ShortcutSlot slot, ushort mask, TimeSpan duration)
    {
        if (!ControllerShortcuts.IsAcceptable(mask)) mask = 0;
        ref var hold = ref _holds[(int)slot];
        var ms = (long)duration.TotalMilliseconds;
        if (hold.Mask == mask && hold.Duration == ms) return;
        // A button already down when a shortcut starts or changes cannot trigger it.
        hold = new Hold { Mask = mask, Duration = ms, WaitForRelease = true };
        Enabled = NeedsHomeReader = false;
        foreach (var item in _holds)
        {
            Enabled |= item.Mask != 0;
            // Non-Sony HID collections only report Guide, never the other buttons of a chord.
            NeedsHomeReader |= item.Mask == ControllerShortcuts.Guide;
        }
        if (!Enabled) { _devices.Clear(); _previous.Clear(); }
    }

    public void Reset()
    {
        _devices.Clear();
        _previous.Clear();
        for (var i = 0; i < _holds.Length; i++)
        {
            _holds[i].Device = null;
            _holds[i].WaitForRelease = true;
        }
    }

    public void BeginSample(Func<uint, ushort?> readSlot, bool readUnbound = false)
    {
        (_previous, _devices) = (_devices, _previous);
        _devices.Clear();
        if (!Enabled && !readUnbound) return;
        for (uint i = 0; i < Slots.Length; i++)
            if (readSlot(i) is { } buttons) Add(Slots[i], buttons);
    }

    public void AddHid(Dictionary<string, ushort> devices)
    {
        foreach (var (path, buttons) in devices) Add(path, buttons);
    }

    internal void CopyGuideSamples(List<GuideButtonSample> destination)
    {
        destination.Clear();
        foreach (var sample in _devices) destination.Add(new(sample.Device, sample.Buttons));
    }

    // A reconnected pad may report a held Guide button or an entire chord.
    // Wait for a new edge on that device, without resetting another pad's hold.
    private void Add(string device, ushort buttons)
    {
        var unreleased = buttons;
        if (buttons != 0)
        {
            foreach (var old in _previous)
            {
                if (old.Device != device) continue;
                unreleased &= old.Unreleased;
                break;
            }
        }
        if (ShortcutDiagnostics.Enabled)
        {
            var changed = true;
            foreach (var old in _previous)
                if (old.Device == device && ((old.Buttons ^ buttons) & ControllerShortcuts.Allowed) == 0) { changed = false; break; }
            if (changed)
            {
                var menu = _holds[(int)ShortcutSlot.Menu].Mask;
                ShortcutDiagnostics.Record("amostra", device, buttons, menu == 0 ? "menu inativo"
                    : (buttons & menu) != menu ? "combinação incompleta"
                    : (buttons & ControllerShortcuts.Allowed) != menu ? "outros botões de atalho pressionados"
                    : (unreleased & menu) == menu ? "aguardando liberação inicial" : "combinação detectada");
            }
        }
        _devices.Add(new(device, buttons, unreleased));
    }

    public bool Fired(ShortcutSlot slot, long now)
    {
        ref var hold = ref _holds[(int)slot];
        if (hold.Mask == 0) return false;
        // After a firing, a partial release on that pad must not re-arm the same gesture.
        if (hold.WaitForRelease && hold.Device is not null)
            foreach (var sample in _devices)
                if (sample.Device == hold.Device && (sample.Buttons & hold.Mask) != 0) return false;

        string? matched = null;
        foreach (var (device, buttons, unreleased) in _devices)
        {
            // Only one exact chord can match. A stick or a shoulder button is irrelevant.
            if ((buttons & ControllerShortcuts.Allowed) != hold.Mask || (unreleased & hold.Mask) == hold.Mask) continue;
            matched ??= device;
            if (device != hold.Device) continue;
            matched = device; // Keep tracking the original pad even if another joined in.
            break;
        }
        if (matched is null)
        {
            if (hold.Device is not null && ShortcutDiagnostics.Enabled)
                ShortcutDiagnostics.Record("atalho", hold.Device, hold.Mask, hold.WaitForRelease
                    ? "liberado" : $"interrompido antes do limite ({now - hold.Since} ms)");
            hold.Device = null;
            hold.WaitForRelease = false;
            return false;
        }
        if (hold.WaitForRelease) return false;
        if (hold.Device != matched)
        {
            hold.Device = matched;
            hold.Since = now;
            if (ShortcutDiagnostics.Enabled)
                ShortcutDiagnostics.Record("atalho", matched, hold.Mask, $"{slot}: aguardando {hold.Duration} ms");
        }
        if (now - hold.Since < hold.Duration) return false;
        hold.WaitForRelease = true;
        if (ShortcutDiagnostics.Enabled)
            ShortcutDiagnostics.Record("atalho", matched, hold.Mask, $"{slot}: acionado após {now - hold.Since} ms");
        return true;
    }
}
