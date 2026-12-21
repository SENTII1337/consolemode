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
    private bool _readingHome;
    private bool _running;
    private bool _disposed;

    public event Action<ShortcutSlot>? Held;

    public ControllerHoldWatcher(DispatcherQueue dispatcher)
    {
        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick += Poll;
    }

    internal void OnResume()
    {
        ConsoleMode.Native.HidDevices.Inventory.Invalidate();
        _holds.Reset();
    }

    public void Configure(ShortcutSlot slot, ushort mask, TimeSpan duration) =>
        _holds.Configure(slot, mask, duration);

    /// <summary>Update reader lifetimes once, after all four shortcuts have been configured.</summary>
    public void Refresh()
    {
        if (_disposed) return;
        if (_readingHome != _holds.NeedsHomeReader)
        {
            _readingHome = _holds.NeedsHomeReader;
            if (_readingHome) HidHomeButtonReader.Acquire();
            else HidHomeButtonReader.Release();
        }
        if (_running == _holds.Enabled) return;
        _running = _holds.Enabled;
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
    }

    private void Poll(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !_running) return;
        if (!ConsoleMode.Native.WindowsSession.IsInteractive) { _holds.Reset(); return; }
        _holds.BeginSample(ReadButtonsWithGuide);
        SonyHidReader.AddShortcutStates(_holds);
        if (_readingHome) HidHomeButtonReader.AddShortcutStates(_holds);
        var now = Environment.TickCount64;
        foreach (var slot in ControllerShortcuts.Slots)
            if (_holds.Fired(slot, now)) Held?.Invoke(slot);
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
