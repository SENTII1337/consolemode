namespace ConsoleMode.Services;

/// <summary>One reusable, per-device sample for all global shortcuts. A hold must be
/// completed by the same device, even when two pads have the same buttons down.</summary>
internal sealed class ShortcutHolds
{
    private static readonly string[] Slots = ["xinput:0", "xinput:1", "xinput:2", "xinput:3"];
    private readonly List<(string Device, ushort Buttons)> _devices = new(8);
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
        if (!Enabled) _devices.Clear();
    }

    public void BeginSample(Func<uint, ushort?> readSlot)
    {
        _devices.Clear();
        if (!Enabled) return;
        for (uint i = 0; i < Slots.Length; i++)
            if (readSlot(i) is > 0 and { } buttons) _devices.Add((Slots[i], buttons));
    }

    public void AddHid(Dictionary<string, ushort> devices)
    {
        foreach (var (path, buttons) in devices)
            if (buttons != 0) _devices.Add((path, buttons));
    }

    public bool Fired(ShortcutSlot slot, long now)
    {
        ref var hold = ref _holds[(int)slot];
        if (hold.Mask == 0) return false;
        string? matched = null;
        foreach (var (device, buttons) in _devices)
        {
            if ((buttons & hold.Mask) != hold.Mask) continue;
            matched ??= device;
            if (device != hold.Device) continue;
            matched = device; // Keep tracking the original pad even if another joined in.
            break;
        }
        if (matched is null)
        {
            hold.Device = null;
            hold.WaitForRelease = false;
            return false;
        }
        if (hold.WaitForRelease) return false;
        if (hold.Device != matched)
        {
            hold.Device = matched;
            hold.Since = now;
        }
        if (now - hold.Since < hold.Duration) return false;
        hold.WaitForRelease = true;
        return true;
    }
}
