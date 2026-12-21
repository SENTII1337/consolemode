namespace ConsoleMode.Services;

internal readonly record struct GuideButtonSample(string Device, ushort Buttons);
public enum GuideButtonAction { None, Steam, ShowConsoleMode, ConsoleOverlay }

/// <summary>One physical source completes a tap sequence. Mirrors and reconnects cannot add taps.</summary>
internal sealed class GuideButtonGesture
{
    internal const long DoubleTapMs = 350;
    internal const long MaxTapMs = 700;
    internal const long OverlayHoldMs = 5000;
    private struct Device { internal bool Armed; internal long Seen; internal ushort Buttons; }
    private readonly Dictionary<string, Device> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _missing = new(8);
    private string? _owner;
    private bool _down, _waiting, _second, _held;
    private long _since, _released, _quietUntil, _frame, _last = long.MinValue;

    internal void Reset()
    {
        _devices.Clear(); _owner = null;
        _down = _waiting = _second = _held = false;
        _quietUntil = 0; _last = long.MinValue;
    }

    internal GuideButtonAction Update(IReadOnlyList<GuideButtonSample> samples, long now)
    {
        if (now < _last) { Reset(); return GuideButtonAction.None; }
        _last = now; _frame++;
        for (var index = 0; index < samples.Count; index++)
        {
            var sample = samples[index];
            _devices.TryGetValue(sample.Device, out var state);
            state.Seen = _frame;
            state.Buttons = (ushort)(sample.Buttons & ControllerShortcuts.Allowed);
            if (state.Buttons == 0) state.Armed = true;
            else if (now < _quietUntil || _owner is not null && _owner != sample.Device) state.Armed = false;
            _devices[sample.Device] = state;
        }
        _missing.Clear();
        foreach (var item in _devices) if (item.Value.Seen != _frame) _missing.Add(item.Key);
        foreach (var id in _missing) _devices.Remove(id);
        if (_owner is not null && !_devices.ContainsKey(_owner)) { Finish(now); return GuideButtonAction.None; }
        if (_owner is null)
        {
            if (now < _quietUntil) return GuideButtonAction.None;
            for (var index = 0; index < samples.Count; index++)
            {
                var sample = samples[index];
                var state = _devices[sample.Device];
                if (!state.Armed || state.Buttons != ControllerShortcuts.Guide) continue;
                _owner = sample.Device;
                state.Armed = false; _devices[_owner] = state;
                break;
            }
            if (_owner is null) return GuideButtonAction.None;
        }
        var buttons = _devices[_owner].Buttons;
        if (buttons is not (0 or ControllerShortcuts.Guide)) { Finish(now); return GuideButtonAction.None; }
        var down = buttons == ControllerShortcuts.Guide;
        if (_waiting && !_down && now - _released > DoubleTapMs)
        {
            if (down) { _waiting = false; _second = false; _down = true; _since = now; }
            else Finish(now);
            return GuideButtonAction.Steam;
        }
        if (down)
        {
            if (!_down) { _down = true; _since = now; _second = _waiting; _waiting = false; }
            if (!_held && now - _since >= OverlayHoldMs)
            {
                _held = true; _waiting = false;
                return GuideButtonAction.ConsoleOverlay;
            }
        }
        else if (_down)
        {
            _down = false;
            if (_held || now - _since >= MaxTapMs) Finish(now);
            else if (_second) { Finish(now); return GuideButtonAction.ShowConsoleMode; }
            else { _waiting = true; _released = now; }
        }
        return GuideButtonAction.None;
    }

    private void Finish(long now)
    {
        _owner = null; _down = _waiting = _second = _held = false;
        _quietUntil = now + DoubleTapMs;
        _devices.Clear(); // Every source must release again, including a delayed Steam Input mirror.
    }

    // Unknown running-game state is left to Steam; never replace its in-game overlay with Big Picture.
    internal static bool OpenBigPicture(bool steamRunning, int? runningAppId) =>
        runningAppId == 0 || !steamRunning && runningAppId is null;
}
