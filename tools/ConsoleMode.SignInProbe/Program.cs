using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.SignInProbe;

/// <summary>Lab-only alternative pointing device. It never reads fields, credentials or other window content.</summary>
internal static class Program
{
    private static readonly string[] Slots = ["xinput:0", "xinput:1", "xinput:2", "xinput:3"];

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) return 2;
        using var current = Process.GetCurrentProcess();
        var ownDesktop = Desktop(GetThreadDesktop(GetCurrentThreadId()));
        if (args.SequenceEqual(["--inspect"]))
        {
            var slots = 0;
            for (uint i = 0; i < 4; i++) if (XInputGetState(i, out _) == 0) slots++;
            var sony = HidDevices.Inventory.Read().Count(p => p.IsGameController && p.VendorId == ControllerMapping.SonyVendorId);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                Schema = 1, Session = current.SessionId, OwnDesktop = ownDesktop,
                InputDesktop = InputDesktop(), UiAccess = HasUiAccess(),
                ActiveConsole = WTSGetActiveConsoleSessionId() == (uint)current.SessionId,
                XInputSlots = slots, SonyCollections = sony,
                Proof = "Current process only. This does not prove pre-logon or Bluetooth support."
            }));
            return 0;
        }
        // There is no installer or registration side effect. Sending requires an explicit lab invocation.
        if (!args.Contains("--lab") || !args.Contains("--run")) return 2;
        var seconds = 120;
        var index = Array.IndexOf(args, "--seconds");
        if (index >= 0 && (index + 1 >= args.Length || !int.TryParse(args[index + 1], out seconds))) return 2;
        if (seconds is < 1 or > 600) return 2;
        if (ownDesktop != "Default" && !HasUiAccess()) return 3;
        if (ownDesktop.Length == 0 || !Active(ownDesktop, current.SessionId)) return 4;

        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
        using var sonyReader = new SonyPointerSource(cancel.Token);
        var owner = new ControllerPointerOwner();
        var pointer = new PointerMotion();
        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        var down = false;
        var samples = new List<ControllerPointerSample>(8);
        try
        {
            while (!cancel.IsCancellationRequested)
            {
                if (!Active(ownDesktop, current.SessionId)) return 4;
                samples.Clear();
                sonyReader.CopyTo(samples);
                for (uint i = 0; i < 4; i++)
                {
                    if (XInputGetState(i, out var state) != 0) continue;
                    samples.Add(new(Slots[i], ControllerMouseMath.FromXInput(state.LX), ControllerMouseMath.FromXInput(state.LY),
                        ControllerMouseMath.FromXInput(state.RX), ControllerMouseMath.FromXInput(state.RY), (state.Buttons & 0x1000) != 0));
                }
                var pad = owner.Select(samples);
                var now = clock.Elapsed;
                var motion = pointer.Step(pad.LeftX, pad.LeftY, Math.Min((now - last).TotalSeconds, .05), GetSystemMetrics(1));
                last = now;
                if (motion != (0, 0) && !Send(1, motion.Dx, motion.Dy, ownDesktop, current.SessionId)) return 5;
                if (pad.A != down)
                {
                    if (!Send(pad.A ? 2u : 4u, 0, 0, ownDesktop, current.SessionId)) return 5;
                    down = pad.A;
                }
                Thread.Sleep(20);
            }
            return 0;
        }
        finally
        {
            if (down) Send(4, 0, 0, ownDesktop, current.SessionId);
        }
    }

    private static bool Active(string desktop, int session) =>
        WTSGetActiveConsoleSessionId() == (uint)session && InputDesktop() == desktop;

    private static bool Send(uint flags, int x, int y, string desktop, int session)
    {
        if (!Active(desktop, session)) return false;
        Input[] input = [new() { Mouse = new() { X = x, Y = y, Flags = flags } }];
        return SendInput(1, input, Marshal.SizeOf<Input>()) == 1;
    }

    private static string InputDesktop()
    {
        var handle = OpenInputDesktop(0, false, 1);
        if (handle == 0) return "";
        try { return Desktop(handle); }
        finally { CloseDesktop(handle); }
    }

    private static string Desktop(nint handle)
    {
        var name = new StringBuilder(256);
        return handle != 0 && GetUserObjectInformation(handle, 2, name, 512, out _) ? name.ToString() : "";
    }

    private static bool HasUiAccess()
    {
        if (!OpenProcessToken(GetCurrentProcess(), 8, out var token)) return false;
        try { return GetTokenInformation(token, 26, out var value, sizeof(int), out _) && value != 0; }
        finally { CloseHandle(token); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;
    }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public nint ExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public MouseInput Mouse; }

    [DllImport("xinput1_4.dll")] private static extern uint XInputGetState(uint slot, out PadState state);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] input, int size);
    [DllImport("user32.dll")] private static extern nint GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("user32.dll")] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder value, int length, out int needed);
    [DllImport("kernel32.dll")] private static extern nint GetCurrentProcess();
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(nint process, uint access, out nint token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(nint token, int type, out int value, int size, out int needed);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
}
