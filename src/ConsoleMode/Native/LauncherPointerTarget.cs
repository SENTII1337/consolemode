using ConsoleMode.Services;

namespace ConsoleMode.Native;

internal static class LauncherPointerTarget
{
    internal static nint Read(string executable, string directory)
    {
        if (!WindowsSession.IsInteractive) return 0;
        var window = NativeWindows.GetForegroundWindow();
        NativeWindows.GetWindowThreadProcessId(window, out var pid);
        if (window == 0 || pid == 0 || pid == Environment.ProcessId) return 0;
        using var process = ProcessLifetime.Open((int)pid);
        if (process is null || !process.IsRunning
            || !LauncherPointerPolicy.IsOwnedImage(process.Image, executable, directory)) return 0;
        return window;
    }
}
