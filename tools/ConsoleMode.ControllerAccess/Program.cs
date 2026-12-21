using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using ConsoleMode.Services;
using ConsoleMode.SignInProbe;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace ConsoleMode.ControllerAccess;

/// <summary>Alternative pointing device for native Windows sign-in. No credential fields, UI Automation or IPC.</summary>
internal static partial class Program
{
    private static readonly string[] Slots = ["xinput:0", "xinput:1", "xinput:2", "xinput:3"];
    private static readonly string Desktop = DesktopName(GetThreadDesktop(GetCurrentThreadId()));
    private static readonly int Session = Process.GetCurrentProcess().SessionId;
    private static readonly bool SystemAccount = WindowsIdentity.GetCurrent().IsSystem;
    private static bool _xinputMissing;

    [STAThread]
    private static int Main(string[] args)
    {
#if CONTROLLER_ACCESS_LAB
        if (args.SequenceEqual(["--lab-proof"])) return RunLabProof();
#endif
        if (args.SequenceEqual(["--configure-user"]))
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Accessibility");
            key.SetValue("Configuration", ControllerAccessPolicy.Configuration(key.GetValue("Configuration") as string,
                "ConsoleModeControllerAccess", true), Microsoft.Win32.RegistryValueKind.String);
            return 0;
        }
        if (args.SequenceEqual(["--inspect"]))
        {
            Console.WriteLine(JsonSerializer.Serialize(new { Session, Desktop, SystemAccount, InputDesktop = InputDesktop() }));
            return 0;
        }
        if (!args.SequenceEqual(["--accessibility"])) return 2;
        using var single = AcquireSingleInstance();
        if (single is null) return 0;
        // The normal-desktop instance remains passive so Windows can manage the AT desktop transition.
        if (Desktop == "Default")
        {
            while (WTSGetActiveConsoleSessionId() == (uint)Session) Thread.Sleep(1000);
            return 0;
        }
        if (Desktop != "Winlogon" || !SystemAccount) return 3;
        var activation = Stopwatch.StartNew();
        while (!ControllerAccessPolicy.MaySend(Desktop, InputDesktop(), SystemAccount,
                   WTSGetActiveConsoleSessionId() == (uint)Session))
        {
            if (activation.Elapsed.TotalSeconds > 10) { Status(0, 0, "DesktopNotActive"); return 3; }
            Thread.Sleep(100);
        }
        using var cancel = new CancellationTokenSource();
        using var sony = new SonyPointerSource(cancel.Token);
#if CONTROLLER_ACCESS_LAB
        using var labCursor = new LabCursor();
#endif
        var gesture = new ControllerAccessGesture();
        var pointer = new PointerMotion();
        var samples = new List<ControllerPointerSample>(8);
        var pads = new List<AccessPad>(8);
        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        long nextStatus = 0, nextKeyboard = 0, nextKeyboardFit = 0;
        int rejected = 0;
        try
        {
            while (ControllerAccessPolicy.MaySend(Desktop, InputDesktop(), SystemAccount,
                       WTSGetActiveConsoleSessionId() == (uint)Session))
            {
                samples.Clear(); pads.Clear();
                sony.CopyTo(samples);
                foreach (var sample in samples)
                {
                    var buttons = sony.Held(sample.Source);
                    var dpad = sony.Dpad(sample.Source);
                    pads.Add(new(sample, (buttons & 0x10) != 0, (buttons & 0x2000) != 0,
                        (dpad & 0x0001) != 0, (dpad & 0x0002) != 0, (dpad & 0x0004) != 0, (dpad & 0x0008) != 0));
                }
                if (!_xinputMissing)
                    for (uint slot = 0; slot < 4; slot++)
                    {
                        if (!TryXInput(slot, out var state)) continue;
                        pads.Add(new(new(Slots[slot], ControllerMouseMath.FromXInput(state.LX), ControllerMouseMath.FromXInput(state.LY),
                                ControllerMouseMath.FromXInput(state.RX), ControllerMouseMath.FromXInput(state.RY), (state.Buttons & 0x1000) != 0),
                            (state.Buttons & 0x10) != 0, (state.Buttons & 0x2000) != 0,
                            (state.Buttons & 0x0001) != 0, (state.Buttons & 0x0002) != 0, (state.Buttons & 0x0004) != 0, (state.Buttons & 0x0008) != 0));
                    }
#if CONTROLLER_ACCESS_LAB
                AddLabInput(pads);
                labCursor.Tick(MaySend());
#endif
                var action = gesture.Update(pads);
                if (Environment.TickCount64 >= nextKeyboardFit)
                {
                    nextKeyboardFit = Environment.TickCount64 + 750;
                    FitKeyboard();
                }
                var now = clock.Elapsed;
                var axes = ControllerAccessPolicy.PointerAxes(action);
                var motion = pointer.Step(axes.X, axes.Y, Math.Min((now - last).TotalSeconds, .05), GetSystemMetrics(1));
                last = now;
                if (MaySend())
                {
                    if (motion != (0, 0) && !Send([Mouse(1, motion.Dx, motion.Dy)])) rejected++;
                    // A complete click is one native batch. Desktop switches cannot leave a held drag behind.
                    if (action.Click && !Send([Mouse(2), Mouse(4)])) rejected++;
                    if (action.Back && !Send([Key(0x1B, 0), Key(0x1B, 2)])) rejected++;
                    if (action.Keyboard && Environment.TickCount64 >= nextKeyboard)
                    {
                        nextKeyboard = Environment.TickCount64 + 750;
                        OpenKeyboard();
                    }
                }
                if (Environment.TickCount64 >= nextStatus)
                {
                    nextStatus = Environment.TickCount64 + 2000;
                    Status(pads.Count, rejected);
                }
                Thread.Sleep(16);
            }
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Status(0, rejected, ex.GetType().Name);
            return 4;
        }
        finally { cancel.Cancel(); }
    }

    private static bool TryXInput(uint slot, out Pad state)
    {
        try { return XInputGetState(slot, out state) == 0; }
        catch (DllNotFoundException) { _xinputMissing = true; state = default; return false; }
    }

    private static void OpenKeyboard()
    {
        if (!MaySend()) return;
        var existing = FindWindow("OSKMainClass", null);
        if (existing != 0) { FitKeyboard(); SetForegroundWindow(existing); return; }
        using var child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "osk.exe"))
            { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory });
    }

    private static void FitKeyboard()
    {
        if (!MaySend()) return;
        var keyboard = FindWindow("OSKMainClass", null);
        if (keyboard == 0 || !GetWindowRect(keyboard, out var rectangle)) return;
        var monitor = MonitorFromWindow(GetForegroundWindow(), 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;
        var work = info.Work;
        var fitted = ControllerAccessPolicy.FitKeyboard(new(rectangle.Left, rectangle.Top, rectangle.Right - rectangle.Left, rectangle.Bottom - rectangle.Top),
            new(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top));
        if (fitted.X != rectangle.Left || fitted.Y != rectangle.Top || fitted.Width != rectangle.Right - rectangle.Left || fitted.Height != rectangle.Bottom - rectangle.Top)
            SetWindowPos(keyboard, 0, fitted.X, fitted.Y, fitted.Width, fitted.Height, 0x14);
    }

    private static bool MaySend()
    {
        if (!ControllerAccessPolicy.MaySend(Desktop, InputDesktop(), SystemAccount,
                WTSGetActiveConsoleSessionId() == (uint)Session)) return false;
        var window = GetForegroundWindow();
        if (window == 0) return false;
        GetWindowThreadProcessId(window, out var pid);
        var handle = OpenProcess(0x1000, false, pid);
        if (handle == 0) return false;
        try
        {
            var image = new StringBuilder(1024);
            var size = image.Capacity;
            if (!QueryFullProcessImageName(handle, 0, image, ref size)) return false;
            var path = image.ToString();
            if (string.Equals(path, Path.Combine(Environment.SystemDirectory, "LogonUI.exe"), StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, Path.Combine(Environment.SystemDirectory, "osk.exe"), StringComparison.OrdinalIgnoreCase)) return true;
            var apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps") + Path.DirectorySeparatorChar;
            return path.StartsWith(apps, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(path).Equals("LockApp.exe", StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseHandle(handle); }
    }

    private static bool Send(Input[] inputs) => MaySend() && SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    private static Input Mouse(uint flags, int x = 0, int y = 0) => new() { Data = new() { Mouse = new() { X = x, Y = y, Flags = flags } } };
    private static Input Key(ushort key, uint flags) => new()
        { Type = 1, Data = new() { Keyboard = new() { Key = key, Scan = (ushort)MapVirtualKey(key, 0), Flags = flags } } };

    private static Mutex? AcquireSingleInstance()
    {
        try
        {
            var name = $"Local\\ConsoleMode.ControllerAccess.{Session}.{Desktop}.{(SystemAccount ? "S" : "U")}";
            var mutex = new Mutex(true, name, out var created);
            if (!created) { mutex.Dispose(); return null; }
            return mutex;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException)
        {
            return null;
        }
    }

    private static void Status(int pads, int rejected, string? error = null)
    {
        try
        {
            // Aggregate health only. Never persist buttons, axes, field contents, account names or device paths.
            var folder = Path.Combine(AppContext.BaseDirectory, "state");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"state-{Session}-Winlogon.json"), JsonSerializer.Serialize(new
                { Schema = 1, Session, Desktop, SystemAccount, Controllers = pads, InputEligible = MaySend(), Rejected = rejected, Error = error, UpdatedUtc = DateTime.UtcNow
#if CONTROLLER_ACCESS_LAB
                    , LabPackets = _labPackets, LabMotionFrames = _labMotionFrames, LabDpadFrames = _labDpadFrames
#endif
                }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static string InputDesktop()
    {
        var handle = OpenInputDesktop(0, false, 1);
        if (handle == 0) return "";
        try { return DesktopName(handle); }
        finally { CloseDesktop(handle); }
    }
    private static string DesktopName(nint desktop)
    {
        var name = new StringBuilder(256);
        return desktop != 0 && GetUserObjectInformation(desktop, 2, name, 512, out _) ? name.ToString() : "";
    }

    [StructLayout(LayoutKind.Sequential)] private struct Pad { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int X, Y; public uint Wheel, Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Explicit)] private struct InputData { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyboardInput Keyboard; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputData Data; }
    [StructLayout(LayoutKind.Sequential)] private struct Rectangle { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rectangle Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rectangle rectangle);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("xinput1_4.dll")] private static extern uint XInputGetState(uint slot, out Pad state);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("kernel32.dll")] private static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(nint handle, uint flags, StringBuilder image, ref int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindow(string className, string? title);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")] private static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] input, int size);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern nint GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("user32.dll")] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode)] private static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder value, int bytes, out int needed);
}
