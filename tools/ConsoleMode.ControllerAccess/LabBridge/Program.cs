using System.Runtime.InteropServices;
using System.Text.Json;
using ConsoleMode.Services;
using ConsoleMode.SignInProbe;

// Host-side test transport only. Reads a physical controller; never injects host input or logs packets.
if (args.Length != 2 || args[0] != "--window-pid" || !uint.TryParse(args[1], out var windowPid)) return;
using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(10));
using var sony = new SonyPointerSource(stop.Token);
var samples = new List<ControllerPointerSample>(8);
while (!stop.IsCancellationRequested)
{
    samples.Clear(); sony.CopyTo(samples);
    var connected = samples.Count > 0;
    var selected = connected ? samples[0] : default;
    var buttons = connected ? sony.Held(selected.Source) : (ushort)0;
    var dpad = connected ? sony.Dpad(selected.Source) : (ushort)0;
    if (!connected)
        for (uint slot = 0; slot < 4; slot++)
        {
            if (Native.XInputGetState(slot, out var state) != 0) continue;
            connected = true; buttons = state.Buttons; dpad = state.Buttons;
            selected = new("xinput", ControllerMouseMath.FromXInput(state.LX), ControllerMouseMath.FromXInput(state.LY), 0, 0, (buttons & 0x1000) != 0);
            break;
        }
    Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var foregroundPid);
    if (foregroundPid != windowPid) { connected = false; selected = default; buttons = 0; dpad = 0; }
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        Connected = connected, X = selected.LeftX, Y = selected.LeftY,
        A = selected.A, Menu = (buttons & 0x10) != 0, B = (buttons & 0x2000) != 0,
        Up = (dpad & 0x0001) != 0, Down = (dpad & 0x0002) != 0,
        Left = (dpad & 0x0004) != 0, Right = (dpad & 0x0008) != 0
    }));
    Thread.Sleep(35);
}
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct Pad { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [DllImport("xinput1_4.dll")] internal static extern uint XInputGetState(uint slot, out Pad state);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint window, out uint pid);
}
