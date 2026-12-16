using Microsoft.Win32;
using System.Text;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>Checks Steam state and closes only its client window without shutting down its process.</summary>
public static class SteamSession
{
    private const string SteamKey = @"Software\Valve\Steam";

    public static bool IsRunning() =>
        ProcessCatalog.IsRunning("steam") || ProcessCatalog.IsRunning("steamwebhelper");

    /// <summary>The id of the game Steam is running, 0 if none, or null if the state is unknown.</summary>
    public static int? RunningAppId()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SteamKey);
            return SteamShutdown.ParseRunningAppId(key?.GetValue("RunningAppID"));
        }
        catch (Exception ex)
        {
            AppLog.Write($"Steam: RunningAppID: {ex.Message}");
            return null;
        }
    }

    /// <summary>Prefer Steam's registry entry. A missing or unreadable entry
    /// leaves the library manifests available as a fallback.</summary>
    public static string? GameName(int appId)
    {
        if (appId <= 0) return null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{SteamKey}\Apps\{appId}");
            if (SteamMetadata.DisplayName(key?.GetValue("Name") as string) is { } name) return name;
        }
        catch (Exception ex) { AppLog.Write($"Steam: nome no registro indisponível ({ex.GetType().Name})"); }

        var steam = Path.GetDirectoryName(FindSteamExe(localOnly: true));
        return string.IsNullOrWhiteSpace(steam) ? null : SteamMetadata.FindName(steam, appId);
    }

    // History requires more than a cached RunningAppID. Some client versions
    // don't publish all these values. In that case leave the interval out.
    internal static bool ConfirmsGame(int appId)
    {
        if (appId <= 0) return false;
        try
        {
            using var app = Registry.CurrentUser.OpenSubKey($@"{SteamKey}\Apps\{appId}");
            if (app?.GetValue("Running") is not 1) return false;
            using var active = Registry.CurrentUser.OpenSubKey($@"{SteamKey}\ActiveProcess");
            if (active?.GetValue("pid") is not int pid) return false;
            using var client = ProcessLifetime.Open(pid);
            return client is { IsRunning: true }
                && Path.GetFileName(client.Image).Equals("steam.exe", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception) { return false; }
    }

    public static string? FindSteamExe() => FindSteamExe(localOnly: false);

    internal static string? FindSteamExe(bool localOnly)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SteamKey);
            var exe = key?.GetValue("SteamExe") as string;
            if (!string.IsNullOrWhiteSpace(exe) && (!localOnly || SteamMetadata.Local(exe)) && File.Exists(exe))
                return Path.GetFullPath(exe);
            var folder = key?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(folder) && (!localOnly || SteamMetadata.Local(folder)))
            {
                var candidate = Path.Combine(folder, "steam.exe");
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
        }
        catch (Exception ex) { AppLog.Write($"Steam: caminho: {ex.Message}"); }
        return null;
    }

    /// <summary>Closes the Steam client window so Steam can move itself to the tray. Never shuts down the process.</summary>
    public static bool CloseWindowToTray()
    {
        try
        {
            var processNames = new Dictionary<int, string>();
            foreach (var name in new[] { "steam", "steamwebhelper" })
                foreach (var id in ProcessCatalog.Ids(name)) processNames[id] = name;
            nint target = 0;
            var title = new StringBuilder(256);
            var className = new StringBuilder(256);
            NativeWindows.EnumWindows((hwnd, _) =>
            {
                NativeWindows.GetWindowThreadProcessId(hwnd, out var processId);
                if (!processNames.TryGetValue(unchecked((int)processId), out var processName)) return true;
                title.Clear();
                className.Clear();
                NativeWindows.GetWindowText(hwnd, title, title.Capacity);
                NativeWindows.GetClassName(hwnd, className, className.Capacity);
                var hasOwner = NativeWindows.GetWindow(hwnd, GwOwner) != 0;
                if (SteamShutdown.IsClientWindowCandidate(processName, title.ToString(), className.ToString(), NativeWindows.IsWindowVisible(hwnd), hasOwner))
                {
                    target = hwnd;
                    return false;
                }
                return true;
            }, 0);
            return target != 0 && NativeWindows.PostMessage(target, NativeWindows.WmClose, 0, 0);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Steam: fechar janela para a bandeja falhou: {ex.Message}");
            return false;
        }
    }

    private const uint GwOwner = 4;
}
