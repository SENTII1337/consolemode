using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;

namespace ConsoleMode.Services;

/// <summary>Poll all configured global shortcuts on one dispatcher timer, including
/// the Xbox Guide button (XInput ordinal 100), Sony HID and other devices' Home buttons.</summary>
public sealed class ControllerHoldWatcher : IDisposable
{
    public const ushort GuideButton = ControllerShortcuts.Guide;
    public static readonly TimeSpan LongHold = TimeSpan.FromMilliseconds(900);
    private static bool _unavailable;
    private readonly DispatcherQueueTimer _timer;
    private readonly ShortcutHolds _holds = new();
    private readonly GuideButtonGesture _guide = new();
    private readonly List<GuideButtonSample> _guideSamples = new(8);
    private readonly XInputSlots _slots = new();
    private readonly Func<uint, ushort?> _readSlot;
    private bool _guideEnabled;
    private bool _readingHome;
    private bool _running;
    private bool _disposed;

    public event Action<ShortcutSlot>? Held;
    public event Action<GuideButtonAction>? GuideGesture;

    public ControllerHoldWatcher(DispatcherQueue dispatcher)
    {
        _readSlot = ReadDueSlot;
        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick += Poll;
    }

    internal void OnResume()
    {
        ConsoleMode.Native.HidDevices.Inventory.Invalidate();
        _slots.Reset();
        _holds.Reset();
        _guide.Reset();
    }

    public void ConfigureGuideGestures(bool enabled)
    {
        if (_guideEnabled == enabled) return;
        _guideEnabled = enabled;
        _guide.Reset();
        _timer.Interval = TimeSpan.FromMilliseconds(enabled ? 20 : 100);
    }

    public void Configure(ShortcutSlot slot, ushort mask, TimeSpan duration) =>
        _holds.Configure(slot, mask, duration);

    /// <summary>Update reader lifetimes once, after all four shortcuts have been configured.</summary>
    public void Refresh()
    {
        if (_disposed) return;
        var needsHome = _guideEnabled || _holds.NeedsHomeReader;
        if (_readingHome != needsHome)
        {
            _readingHome = needsHome;
            if (_readingHome) HidHomeButtonReader.Acquire();
            else HidHomeButtonReader.Release();
        }
        var enabled = _guideEnabled || _holds.Enabled;
        if (_running == enabled) return;
        _running = enabled;
        if (_running)
        {
            SonyHidReader.Acquire();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            SonyHidReader.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= Poll;
        if (_readingHome) HidHomeButtonReader.Release();
        if (_running) SonyHidReader.Release();
        Held = null;
        GuideGesture = null;
    }

    private void Poll(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !_running) return;
        if (!ConsoleMode.Native.WindowsSession.IsInteractive) { _holds.Reset(); _guide.Reset(); return; }
        _holds.BeginSample(_readSlot, _guideEnabled);
        SonyHidReader.AddShortcutStates(_holds);
        if (_readingHome) HidHomeButtonReader.AddShortcutStates(_holds);
        var now = Environment.TickCount64;
        if (_guideEnabled)
        {
            _holds.CopyGuideSamples(_guideSamples);
            var action = _guide.Update(_guideSamples, now);
            if (action != GuideButtonAction.None) GuideGesture?.Invoke(action);
        }
        foreach (var slot in ControllerShortcuts.Slots)
            if (_holds.Fired(slot, now)) Held?.Invoke(slot);
    }

    private ushort? ReadDueSlot(uint slot)
    {
        var now = Environment.TickCount64;
        if (!_slots.IsDue(slot, now)) return null;
        var buttons = ReadButtonsWithGuide(slot);
        _slots.Record(slot, buttons is not null, now);
        return buttons;
    }

    /// <summary>Buttons held per XInput slot or Sony HID path, for shortcut capture.</summary>
    public static IReadOnlyDictionary<string, ushort> ReadHeldByDevice()
    {
        var held = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, buttons) in SonyHidReader.ReadStates()) held[$"sony:{path}"] = buttons;
        foreach (var (path, buttons) in HidHomeButtonReader.ReadStates()) held[$"home:{path}"] = buttons;
        for (uint i = 0; i < 4; i++)
            if (ReadButtonsWithGuide(i) is { } buttons) held[$"xinput:{i}"] = buttons;
        return held;
    }

    /// <summary>
    /// The buttons of one XInput slot as the shortcuts see them, Guide included (XInputGetStateEx); null when the slot
    /// is empty or XInput 1.4 isn't there. For the controller test.
    /// </summary>
    public static ushort? ReadButtonsWithGuide(uint slot)
    {
        if (_unavailable) return null;
        try
        {
            return XInputGetStateEx(slot, out var state) == 0 ? state.Gamepad.wButtons : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            AppLog.Write($"Controle: atalhos indisponíveis: {ex.Message}");
            _unavailable = true;
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputGamepad
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint dwPacketNumber;
        public XInputGamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "#100")]
    private static extern uint XInputGetStateEx(uint userIndex, out XInputState state);
}
