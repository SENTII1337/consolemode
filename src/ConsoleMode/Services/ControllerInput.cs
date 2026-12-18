using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Dispatching;
using Windows.Gaming.Input;

namespace ConsoleMode.Services;

public enum ControllerAction
{
    Confirm,
    Back,
    Up,
    Down,
    Left,
    Right,
    /// <summary>Start / Options / +</summary>
    Menu,
    /// <summary>X on Xbox, Square on PlayStation.</summary>
    Option,
    /// <summary>Y on Xbox, Triangle on PlayStation.</summary>
    Alt,
    /// <summary>L1 / LB: previous tab.</summary>
    PreviousTab,
    /// <summary>R1 / RB: next tab.</summary>
    NextTab
}

public enum ControllerFamily
{
    None,
    Xbox,
    PlayStation,
    Other
}

/// <summary>
/// Polls game controllers and raises <see cref="Pressed"/> for face buttons and directions.
/// Three sources, in this order: XInput (Xbox-style pads, works even without focus),
/// Windows.Gaming.Input.Gamepad (pads Windows standardises but XInput didn't answer for),
/// and RawGameController (PlayStation / other HID pads, foreground only).
/// Directions auto-repeat while held, like a console menu. A device that throws is skipped
/// on its own, so one bad pad never silences the others.
/// </summary>
public sealed class ControllerInput : IDisposable
{
    private const ushort XInputDpadUp = 0x0001;
    private const ushort XInputDpadDown = 0x0002;
    private const ushort XInputDpadLeft = 0x0004;
    private const ushort XInputDpadRight = 0x0008;
    private const ushort XInputStart = 0x0010;
    private const ushort XInputLb = 0x0100;
    private const ushort XInputRb = 0x0200;
    private const ushort XInputA = 0x1000;
    private const ushort XInputB = 0x2000;
    private const ushort XInputX = 0x4000;
    private const ushort XInputY = 0x8000;
    private const short StickThreshold = 16000;

    private static readonly ControllerAction[] AllActions = Enum.GetValues<ControllerAction>();
    private static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(120);
    private static readonly HashSet<string> LoggedDeviceErrors = [];

    private readonly DispatcherQueueTimer _timer;
    private readonly bool[] _prev = new bool[AllActions.Length];
    private readonly DateTime[] _nextRepeat = new DateTime[AllActions.Length];
    private readonly SampleWorkspace _workspace = new();
    private readonly bool[] _held = new bool[AllActions.Length];
    private bool _primed;
    private int _sonyConnection;
    private bool _loggedError;

    public event Action<ControllerAction>? Pressed;

    /// <summary>
    /// Only act while this returns true (e.g. our window is in the foreground). Reading resumes
    /// primed, so a button held while inactive doesn't fire on the way back.
    /// </summary>
    public Func<bool>? IsActive { get; set; }
    internal bool WaitForNeutral { get; set; }
    internal ShortcutNavigation? ShortcutNavigation { set => _workspace.Navigation = value; }

    public ControllerInput(DispatcherQueue dispatcher)
    {
        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(30);
        _timer.Tick += Poll;
    }

    /// <summary>
    /// RawGameController.RawGameControllers fills in asynchronously after first use;
    /// touching it at startup means the list is ready when a prompt shows up.
    /// </summary>
    public static void Warmup()
    {
        try
        {
            _ = RawGameController.RawGameControllers.Count;
            _ = Gamepad.Gamepads.Count;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Controles: Windows.Gaming.Input indisponível: {ex.Message}");
        }
    }

    /// <summary>Which button symbols to show: PlayStation wins if one is plugged in.</summary>
    public static ControllerFamily DetectFamily()
    {
        try
        {
            foreach (var raw in RawGameController.RawGameControllers)
            {
                if (raw.HardwareVendorId == ControllerMapping.SonyVendorId) return ControllerFamily.PlayStation;
            }
        }
        catch { /* WGI missing: fall through to XInput */ }

        for (uint i = 0; i < 4; i++)
        {
            if (TryGetXInput(i, out _)) return ControllerFamily.Xbox;
        }

        try
        {
            if (RawGameController.RawGameControllers.Count > 0 || Gamepad.Gamepads.Count > 0) return ControllerFamily.Other;
        }
        catch { /* ignore */ }
        return ControllerFamily.None;
    }

    /// <summary>
    /// Also read PlayStation pads straight from HID (SonyHidReader). Windows.Gaming.Input only
    /// reaches the foreground window, so a menu shown over a game that keeps the focus needs this.
    /// </summary>
    public bool ReadSonyHid { get; init; }

    public bool IsRunning => _timer.IsRunning;

    public void Start()
    {
        if (_timer.IsRunning) return;
        _primed = false;
        if (ReadSonyHid) SonyHidReader.Acquire();
        _timer.Start();
    }

    public void Stop()
    {
        if (!_timer.IsRunning) return;
        _timer.Stop();
        _workspace.Raw.Clear();
        _workspace.InvalidGamepads.Clear();
        _workspace.Seen.Clear();
        _workspace.Removed.Clear();
        _workspace.Present.Clear();
        if (ReadSonyHid) SonyHidReader.Release();
    }

    public void Dispose()
    {
        Stop();
        _timer.Tick -= Poll;
    }

    private void Poll(DispatcherQueueTimer timer, object args)
    {
        if (IsActive is not null && !IsActive())
        {
            _primed = false;
            return;
        }

        var held = _held;
        Array.Clear(held);
        try
        {
            var previousSlots = _workspace.XInput;
            ReadAll(held, null, _workspace);
            if (_workspace.Navigation is not null && previousSlots != _workspace.XInput) _primed = false;
            if (_workspace.NewDevice) _primed = false;
            if (ReadSonyHid)
            {
                var (buttons, connection) = SonyHidReader.ReadNavigation(_workspace.Navigation);
                if (connection != _sonyConnection) _primed = false;
                _sonyConnection = connection;
                ReadSony(held, buttons);
            }
        }
        catch (Exception ex)
        {
            // Enumeration itself failed; skip the sample instead of going deaf for good (from PR #17).
            if (!_loggedError) AppLog.Write($"Controles: {ex.Message}");
            _loggedError = true;
            _primed = false;
            return;
        }

        if (WaitForNeutral)
        {
            // Swallow the opening gesture, including a partial virtual mirror. An unrelated
            // stick or D-pad held in the game must not lock the entire panel.
            if (held[(int)ControllerAction.Confirm] || held[(int)ControllerAction.Back]
                || held[(int)ControllerAction.Menu] || held[(int)ControllerAction.Alt]
                || held[(int)ControllerAction.Option]) return;
            WaitForNeutral = false;
            _primed = false;
        }

        if (_workspace.Navigation is { } navigation)
        {
            var faces = (held[(int)ControllerAction.Confirm] ? XInputA : 0)
                | (held[(int)ControllerAction.Back] ? XInputB : 0)
                | (held[(int)ControllerAction.Option] ? XInputX : 0)
                | (held[(int)ControllerAction.Alt] ? XInputY : 0);
            var active = navigation.Read((ushort)faces, _primed);
            held[(int)ControllerAction.Confirm] = (active & XInputA) != 0;
            held[(int)ControllerAction.Back] = (active & XInputB) != 0;
            held[(int)ControllerAction.Option] = (active & XInputX) != 0;
            held[(int)ControllerAction.Alt] = (active & XInputY) != 0;
        }

        // A diagonal on the D-pad or stick moves vertically, the common case in these lists.
        if (held[(int)ControllerAction.Up] || held[(int)ControllerAction.Down])
            held[(int)ControllerAction.Left] = held[(int)ControllerAction.Right] = false;

        // First sample only records state, so a button already held when the prompt opens
        // (e.g. the A that launched console mode) doesn't answer it.
        var now = DateTime.UtcNow;
        for (var i = 0; i < held.Length; i++)
        {
            var action = AllActions[i];
            if (held[i] && !_prev[i])
            {
                if (_primed) Pressed?.Invoke(action);
                _nextRepeat[i] = now + RepeatDelay;
            }
            else if (held[i] && IsDirection(action) && now >= _nextRepeat[i])
            {
                if (_primed) Pressed?.Invoke(action);
                _nextRepeat[i] = now + RepeatInterval;
            }
            _prev[i] = held[i];
        }
        _primed = true;
    }

    private static bool IsDirection(ControllerAction action) =>
        action is ControllerAction.Up or ControllerAction.Down or ControllerAction.Left or ControllerAction.Right;

    /// <summary>One sample from every source. <paramref name="diag"/> collects what the test screen shows.</summary>
    private static void ReadAll(bool[] held, StringBuilder? diag, SampleWorkspace workspace)
    {
        workspace.NewDevice = false;
        var xinputPads = ReadXInput(held, diag, workspace);
        var invalidGamepads = ReadRaw(held, xinputPads, diag, workspace);
        if (ControllerMapping.ShouldReadGamepads(xinputPads)) ReadGamepads(held, diag, invalidGamepads, workspace);
        else workspace.Gamepads = 0;
    }

    /// <summary>SonyHidReader bits use the XInput layout, so they map like an Xbox pad.</summary>
    private static void ReadSony(bool[] held, ushort b)
    {
        held[(int)ControllerAction.Confirm] |= (b & XInputA) != 0;
        held[(int)ControllerAction.Back] |= (b & XInputB) != 0;
        held[(int)ControllerAction.Option] |= (b & XInputX) != 0;
        held[(int)ControllerAction.Alt] |= (b & XInputY) != 0;
        held[(int)ControllerAction.PreviousTab] |= (b & XInputLb) != 0;
        held[(int)ControllerAction.NextTab] |= (b & XInputRb) != 0;
        held[(int)ControllerAction.Menu] |= (b & XInputStart) != 0;
        held[(int)ControllerAction.Up] |= (b & XInputDpadUp) != 0;
        held[(int)ControllerAction.Down] |= (b & XInputDpadDown) != 0;
        held[(int)ControllerAction.Left] |= (b & XInputDpadLeft) != 0;
        held[(int)ControllerAction.Right] |= (b & XInputDpadRight) != 0;
    }

    private static int ReadXInput(bool[] held, StringBuilder? diag, SampleWorkspace workspace)
    {
        var count = 0;
        var connected = 0;
        for (uint i = 0; i < 4; i++)
        {
            if (!TryGetXInput(i, out var state)) continue;
            count++;
            connected |= 1 << (int)i;
            var b = state.Gamepad.wButtons;
            if (workspace.Navigation is { } navigation)
                navigation.Observe(navigation.NeedsGuide ? ControllerHoldWatcher.ReadButtonsWithGuide(i) ?? b : b);
            held[(int)ControllerAction.Confirm] |= (b & XInputA) != 0;
            held[(int)ControllerAction.Back] |= (b & XInputB) != 0;
            held[(int)ControllerAction.Option] |= (b & XInputX) != 0;
            held[(int)ControllerAction.Alt] |= (b & XInputY) != 0;
            held[(int)ControllerAction.PreviousTab] |= (b & XInputLb) != 0;
            held[(int)ControllerAction.NextTab] |= (b & XInputRb) != 0;
            held[(int)ControllerAction.Menu] |= (b & XInputStart) != 0;
            held[(int)ControllerAction.Up] |= (b & XInputDpadUp) != 0 || state.Gamepad.sThumbLY > StickThreshold;
            held[(int)ControllerAction.Down] |= (b & XInputDpadDown) != 0 || state.Gamepad.sThumbLY < -StickThreshold;
            held[(int)ControllerAction.Left] |= (b & XInputDpadLeft) != 0 || state.Gamepad.sThumbLX < -StickThreshold;
            held[(int)ControllerAction.Right] |= (b & XInputDpadRight) != 0 || state.Gamepad.sThumbLX > StickThreshold;
            if (diag is not null)
            {
                // XInputGetState never has the Guide button; the shortcuts read it with XInputGetStateEx, so show that.
                var withGuide = ControllerHoldWatcher.ReadButtonsWithGuide(i) ?? b;
                if (withGuide != 0 || state.Gamepad.bLeftTrigger > 30 || state.Gamepad.bRightTrigger > 30
                    || Math.Abs((int)state.Gamepad.sThumbLX) > StickThreshold || Math.Abs((int)state.Gamepad.sThumbLY) > StickThreshold)
                    workspace.Active.Add($"XInput {i + 1}");
                var guide = (withGuide & ControllerHoldWatcher.GuideButton) != 0 ? " (Guide)" : "";
                var observed = workspace.Shortcuts!.Describe($"xinput:{i}", withGuide, false);
                diag.AppendLine($"XInput {i + 1} · {ShortcutDiagnostics.Bits(withGuide, false)}{guide} · {observed} · LX={state.Gamepad.sThumbLX} LY={state.Gamepad.sThumbLY}");
            }
        }
        workspace.NewDevice |= (connected & ~workspace.XInput) != 0;
        workspace.XInput = connected;
        return count;
    }

    private static void ReadGamepads(bool[] held, StringBuilder? diag, HashSet<Gamepad> invalidGamepads, SampleWorkspace workspace)
    {
        var index = 0;
        foreach (var pad in Gamepad.Gamepads)
        {
            index++;
            if (invalidGamepads.Contains(pad))
            {
                diag?.AppendLine($"WGI {index} · {LocalizationService.Get("ControllerInvalidRead")}");
                continue;
            }
            try
            {
                var r = pad.GetCurrentReading();
                var b = r.Buttons;
                held[(int)ControllerAction.Confirm] |= b.HasFlag(GamepadButtons.A);
                held[(int)ControllerAction.Back] |= b.HasFlag(GamepadButtons.B);
                held[(int)ControllerAction.Option] |= b.HasFlag(GamepadButtons.X);
                held[(int)ControllerAction.Alt] |= b.HasFlag(GamepadButtons.Y);
                held[(int)ControllerAction.PreviousTab] |= b.HasFlag(GamepadButtons.LeftShoulder);
                held[(int)ControllerAction.NextTab] |= b.HasFlag(GamepadButtons.RightShoulder);
                held[(int)ControllerAction.Menu] |= b.HasFlag(GamepadButtons.Menu);
                held[(int)ControllerAction.Up] |= b.HasFlag(GamepadButtons.DPadUp) || r.LeftThumbstickY > 0.5;
                held[(int)ControllerAction.Down] |= b.HasFlag(GamepadButtons.DPadDown) || r.LeftThumbstickY < -0.5;
                held[(int)ControllerAction.Left] |= b.HasFlag(GamepadButtons.DPadLeft) || r.LeftThumbstickX < -0.5;
                held[(int)ControllerAction.Right] |= b.HasFlag(GamepadButtons.DPadRight) || r.LeftThumbstickX > 0.5;
                if (diag is not null && (b != GamepadButtons.None || Math.Abs(r.LeftThumbstickX) > 0.5
                    || Math.Abs(r.LeftThumbstickY) > 0.5 || r.LeftTrigger > 0.12 || r.RightTrigger > 0.12))
                    workspace.Active.Add($"WGI {index}");
                diag?.AppendLine($"WGI {index} · {b} LX={r.LeftThumbstickX:F2} LY={r.LeftThumbstickY:F2}");
            }
            catch (Exception ex)
            {
                LogDeviceOnce("Gamepad", ex);
                diag?.AppendLine($"WGI {index} · {LocalizationService.Get("ControllerInvalidRead")} ({ex.GetType().Name})");
            }
        }
        // Count the devices we actually visited, without extra WinRT calls on every tick.
        workspace.NewDevice |= index > workspace.Gamepads;
        workspace.Gamepads = index;
    }

    private static readonly Dictionary<string, int> NoisyStreaks = [];
    private static readonly HashSet<string> DistrustedPads = [];
    private static readonly HashSet<string> CenteredSticks = [];
    private static readonly HashSet<string> UncenteredLogged = [];

    private sealed class SampleWorkspace
    {
        public int XInput, Gamepads;
        public ShortcutObservations? Shortcuts { get; init; }
        public ShortcutNavigation? Navigation { get; set; }
        public bool NewDevice;
        public HashSet<string> Active { get; } = [];
        public HashSet<Gamepad> InvalidGamepads { get; } = [];
        public HashSet<string> Present { get; } = [];
        public HashSet<RawGameController> Seen { get; } = [];
        public Dictionary<RawGameController, RawBuffers> Raw { get; } = [];
        public List<RawGameController> Removed { get; } = [];
    }

    private sealed class RawBuffers
    {
        public string Name { get; }
        public string Device { get; }
        public bool[] Buttons { get; }
        public GameControllerSwitchPosition[] Switches { get; }
        public double[] Axes { get; }
        public RawBuffers(RawGameController raw)
        {
            Name = SafeName(raw);
            Device = DeviceKey(raw, Name);
            Buttons = new bool[raw.ButtonCount];
            Switches = new GameControllerSwitchPosition[raw.SwitchCount];
            Axes = new double[raw.AxisCount];
        }
    }

    private static HashSet<Gamepad> ReadRaw(bool[] held, int xinputPads, StringBuilder? diag, SampleWorkspace workspace)
    {
        var invalidGamepads = workspace.InvalidGamepads;
        var present = workspace.Present;
        invalidGamepads.Clear();
        present.Clear();
        workspace.Seen.Clear();
        foreach (var raw in RawGameController.RawGameControllers)
        {
            workspace.Seen.Add(raw);
            var name = "HID";
            try
            {
                if (!workspace.Raw.TryGetValue(raw, out var buffers)
                    || buffers.Buttons.Length != raw.ButtonCount || buffers.Switches.Length != raw.SwitchCount || buffers.Axes.Length != raw.AxisCount)
                {
                    workspace.Raw[raw] = buffers = new RawBuffers(raw);
                    workspace.NewDevice = true;
                }
                name = buffers.Name;
                var device = buffers.Device;
                present.Add(device);
                var gamepad = Gamepad.FromGameController(raw);
                var isGamepad = gamepad is not null;
                if (DistrustedPads.Contains(name))
                {
                    if (gamepad is not null) invalidGamepads.Add(gamepad);
                    diag?.AppendLine($"HID {name} · {LocalizationService.Get("ControllerInvalidRead")}");
                    continue;
                }
                // Xbox pads also show up here; XInput already covers them, unless XInput saw nothing.
                if (!ControllerMapping.ShouldReadHid(isGamepad, xinputPads)) continue;
                if (raw.ButtonCount < 2) continue;

                var buttons = buffers.Buttons;
                var switches = buffers.Switches;
                var axes = buffers.Axes;
                raw.GetCurrentReading(buttons, switches, axes);

                // A pad with impossible readings is ignored (see ControllerMapping.MaxSimultaneousHidButtons).
                var pressedCount = buttons.Count(on => on);
                NoisyStreaks.TryGetValue(name, out var streak);
                var distrust = ControllerMapping.UpdateHidTrust(pressedCount, ref streak);
                NoisyStreaks[name] = streak;
                if (distrust)
                {
                    DistrustedPads.Add(name);
                    AppLog.Write($"Controles: {name} ignorado: leitura inválida ({pressedCount} botões ao mesmo tempo); reabra o app para tentar de novo");
                    if (gamepad is not null) invalidGamepads.Add(gamepad);
                    continue;
                }
                if (pressedCount > ControllerMapping.MaxSimultaneousHidButtons)
                {
                    if (gamepad is not null) invalidGamepads.Add(gamepad);
                    continue;
                }

                var (confirmIndex, backIndex, optionIndex, altIndex, menuIndex) = ControllerMapping.HidIndices(raw.HardwareVendorId);
                Set(held, ControllerAction.Confirm, buttons, confirmIndex);
                Set(held, ControllerAction.Back, buttons, backIndex);
                Set(held, ControllerAction.Option, buttons, optionIndex);
                Set(held, ControllerAction.Alt, buttons, altIndex);
                Set(held, ControllerAction.PreviousTab, buttons, ControllerMapping.HidShoulderLeft);
                Set(held, ControllerAction.NextTab, buttons, ControllerMapping.HidShoulderRight);
                Set(held, ControllerAction.Menu, buttons, menuIndex);

                // D-pad is the first hat switch; the left stick is axes 0 (X) and 1 (Y, 0 = up).
                if (switches.Length > 0)
                {
                    var s = switches[0];
                    held[(int)ControllerAction.Up] |= s is GameControllerSwitchPosition.Up or GameControllerSwitchPosition.UpLeft or GameControllerSwitchPosition.UpRight;
                    held[(int)ControllerAction.Down] |= s is GameControllerSwitchPosition.Down or GameControllerSwitchPosition.DownLeft or GameControllerSwitchPosition.DownRight;
                    held[(int)ControllerAction.Left] |= s is GameControllerSwitchPosition.Left or GameControllerSwitchPosition.UpLeft or GameControllerSwitchPosition.DownLeft;
                    held[(int)ControllerAction.Right] |= s is GameControllerSwitchPosition.Right or GameControllerSwitchPosition.UpRight or GameControllerSwitchPosition.DownRight;
                }
                var stick = false;
                if (axes.Length > 1)
                {
                    // The stick counts only once it has been seen centred: one stuck at 0 would hold Up forever.
                    bool counts, firstMiss = false;
                    lock (CenteredSticks)
                    {
                        if (ControllerMapping.StickCentered(axes[0], axes[1])) CenteredSticks.Add(device);
                        counts = CenteredSticks.Contains(device);
                        if (!counts) firstMiss = UncenteredLogged.Add(device);
                    }
                    if (counts)
                    {
                        var (l, r, u, d) = ControllerMapping.StickDirections(axes[0], axes[1]);
                        stick = l || r || u || d;
                        held[(int)ControllerAction.Left] |= l;
                        held[(int)ControllerAction.Right] |= r;
                        held[(int)ControllerAction.Up] |= u;
                        held[(int)ControllerAction.Down] |= d;
                    }
                    else if (firstMiss)
                    {
                        AppLog.Write($"Controles: {name}: analógico fora do centro desde o início (x={axes[0]:F2}, y={axes[1]:F2}); ignorado até voltar ao centro, o direcional e os botões continuam valendo");
                    }
                }

                if (diag is not null)
                {
                    if (pressedCount != 0 || stick || switches.Length > 0 && switches[0] != GameControllerSwitchPosition.Center)
                        workspace.Active.Add(name);
                    var pressed = string.Join(",", buttons.Select((on, i) => on ? i.ToString() : null).Where(s => s is not null));
                    var axisText = string.Join(" ", axes.Take(4).Select((a, i) => $"a{i}={a:F2}"));
                    diag.AppendLine($"HID {name} · [{pressed}] POV={(switches.Length > 0 ? switches[0].ToString() : "-")} {axisText}");
                }
            }
            catch (Exception ex)
            {
                // One pad that throws (unplugged mid-read, driver quirk) must not silence the rest.
                LogDeviceOnce(name, ex);
                diag?.AppendLine($"HID {name} · {LocalizationService.Get("ControllerInvalidRead")} ({ex.GetType().Name})");
            }
        }
        workspace.Removed.Clear();
        foreach (var raw in workspace.Raw.Keys)
            if (!workspace.Seen.Contains(raw)) workspace.Removed.Add(raw);
        foreach (var raw in workspace.Removed) workspace.Raw.Remove(raw);
        // A pad that left (unplugged, asleep) has to be seen centred again when it comes back.
        lock (CenteredSticks)
        {
            CenteredSticks.IntersectWith(present);
            UncenteredLogged.IntersectWith(present);
        }
        return invalidGamepads;
    }

    private static void Set(bool[] held, ControllerAction action, bool[] buttons, int index)
    {
        if (index >= 0 && index < buttons.Length) held[(int)action] |= buttons[index];
    }

    private static string DeviceKey(RawGameController raw, string name)
    {
        try { return string.IsNullOrEmpty(raw.NonRoamableId) ? name : raw.NonRoamableId; }
        catch { return name; }
    }

    private static string SafeName(RawGameController raw)
    {
        try { return $"{raw.DisplayName} ({raw.HardwareVendorId:X4}:{raw.HardwareProductId:X4})"; }
        catch { return "?"; }
    }

    private static void LogDeviceOnce(string name, Exception ex)
    {
        lock (LoggedDeviceErrors)
        {
            if (!LoggedDeviceErrors.Add(name)) return;
        }
        AppLog.Write($"Controles: {name}: {ex.Message}");
    }

    // ── Diagnostics (Settings → Test controller, and the startup log) ──

    /// <summary>Every device Windows lists, one line each, for the log and the test screen.</summary>
    public static string DescribeDevices() => DescribeDevices(localized: false);

    internal static string DescribeDevices(bool localized)
    {
        var sb = new StringBuilder();
        var xinput = 0;
        for (uint i = 0; i < 4; i++)
        {
            if (!TryGetXInput(i, out _)) continue;
            xinput++;
            sb.AppendLine(localized ? $"XInput {i + 1} · {ControllerBattery.Connection(ControllerBatteryMonitor.XInputLink(i))}"
                : $"XInput #{i}: conectado");
        }
        try
        {
            var index = 0;
            foreach (var pad in Gamepad.Gamepads)
            {
                if (!localized) sb.AppendLine("Gamepad (Windows.Gaming.Input): " + (ControllerMapping.ShouldReadGamepads(xinput) ? "lido" : "coberto pelo XInput"));
                else if (ControllerMapping.ShouldReadGamepads(xinput))
                    sb.AppendLine($"WGI {++index} · {ControllerBattery.Connection(pad.IsWireless)}");
            }
            foreach (var raw in RawGameController.RawGameControllers)
            {
                var isGamepad = Gamepad.FromGameController(raw) is not null;
                if (localized)
                {
                    var source = ControllerMapping.ShouldReadHid(isGamepad, xinput) ? "HID" : "XInput";
                    bool? wireless = null;
                    try { wireless = raw.IsWireless; } catch { }
                    sb.AppendLine($"{source} · {SafeName(raw)} · {ControllerBattery.Connection(wireless)}");
                    continue;
                }
                sb.AppendLine($"HID {SafeName(raw)}: botões={raw.ButtonCount} switches={raw.SwitchCount} eixos={raw.AxisCount} gamepad={(isGamepad ? "sim" : "não")} " +
                              $"leitura={(ControllerMapping.ShouldReadHid(isGamepad, xinput) ? "sim" : "não (XInput cobre)")}");
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"Windows.Gaming.Input: {(localized ? LocalizationService.Get("ControllerInvalidRead") : ex.Message)}");
        }
        return sb.Length == 0 ? (localized ? LocalizationService.Get("ControllerNone") : "nenhum controle detectado") : sb.ToString().TrimEnd();
    }

    /// <summary>One live sample with raw values, plus the actions the app would derive from it.</summary>
    public static string SampleDiagnostics() => new DiagnosticReader().Read(out _);

    internal sealed class DiagnosticReader
    {
        private readonly bool[] _held = new bool[AllActions.Length];
        private readonly StringBuilder _diag = new();
        private readonly SampleWorkspace _workspace = new() { Shortcuts = new() };
        internal ShortcutObservations Shortcuts => _workspace.Shortcuts!;

        internal string Read(out string active)
        {
            Array.Clear(_held);
            _diag.Clear();
            _workspace.Active.Clear();
            try { ReadAll(_held, _diag, _workspace); }
            catch (Exception ex) { _diag.AppendLine($"{LocalizationService.Get("ControllerInvalidRead")} ({ex.GetType().Name})"); }
            active = string.Join(" · ", _workspace.Active);
            var actions = string.Join(" ", AllActions.Where(a => _held[(int)a]));
            _diag.Append($"→ {(actions.Length == 0 ? "—" : actions)}");
            return _diag.ToString();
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

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint userIndex, out XInputState state);

    private static bool TryGetXInput(uint index, out XInputState state)
    {
        state = default;
        try
        {
            return XInputGetState(index, out state) == 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
    }
}
