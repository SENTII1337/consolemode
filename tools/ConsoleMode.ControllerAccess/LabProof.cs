#if CONTROLLER_ACCESS_LAB
using System.Runtime.InteropServices;
using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.ControllerAccess;

internal static partial class Program
{
    private static int RunLabProof()
    {
        if (!SystemAccount || Desktop != "Winlogon") return 3;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!MaySend() && clock.Elapsed.TotalSeconds < 15) Thread.Sleep(100);
        var eligible = MaySend();
        GetCursorPos(out var before);
        var moved = eligible && Send([Mouse(1, 35, 0)]);
        Thread.Sleep(100);
        GetCursorPos(out var after);
        if (moved) Send([Mouse(1, before.X - after.X, before.Y - after.Y)]);
        var keyboardError = "";
        try { OpenKeyboard(); }
        catch (Exception ex) { keyboardError = ex.GetType().Name + ": " + ex.Message; }
        clock.Restart();
        while (FindWindow("OSKMainClass", null) == 0 && clock.Elapsed.TotalSeconds < 15) Thread.Sleep(100);
        var keyboard = FindWindow("OSKMainClass", null) != 0;
        var folder = Path.Combine(AppContext.BaseDirectory, "state");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "lab-proof.json"), JsonSerializer.Serialize(new
        {
            Desktop, SystemAccount, Eligible = eligible, MoveAccepted = moved,
            CursorChanged = before.X != after.X || before.Y != after.Y,
            SystemKeyboardVisible = keyboard, KeyboardError = keyboardError
        }));
        return eligible && moved && keyboard ? 0 : 5;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
}
#endif
