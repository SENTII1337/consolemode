using ConsoleMode.Services;
using Microsoft.Win32;

namespace ConsoleMode.Native;

/// <summary>Called by the engine worker, never by the XAML or mouse polling threads.</summary>
internal sealed class SteamLauncherPointerReader
{
    private string? _file;
    private DateTime _written;
    private long _nextRead;
    private byte[]? _bytes;
    private readonly SteamShortcutLookup _shortcuts = new();
    private readonly SteamLauncherLease _lease = new();
    private uint _parsedId;
    private LauncherPointerProfile? _profile;
    private string? _nativeRoot;
    private uint _nativeId;
    private long _nextNativeRead;
    private LauncherPointerProfile? _nativeProfile;

    internal LauncherPointerProfile? Read()
    {
        try
        {
            if (!WindowsSession.IsInteractive) return null;
            using var active = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
            using var state = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var appId = SteamShortcuts.RunningId(state?.GetValue("RunningAppID"));
            var account = SteamShortcuts.RunningId(active?.GetValue("ActiveUser"));
            if (appId is null || account is null or 0 || active?.GetValue("pid") is not int pid)
                return _lease.Select(null, 0, null, Environment.TickCount64);
            var steam = SteamSession.FindSteamExe(localOnly: true);
            using var process = ProcessLifetime.Open(pid);
            if (steam is null || process is not { IsRunning: true }
                || !string.Equals(process.Image, steam, StringComparison.OrdinalIgnoreCase))
                return _lease.Select(null, 0, null, Environment.TickCount64);
            if (appId == 0) return _lease.Select(0, account.Value, null, Environment.TickCount64);
            var root = Path.GetDirectoryName(steam)!;
            var now = Environment.TickCount64;
            if (SteamLauncherProfiles.Supported(appId.Value))
            {
                if (_nativeRoot != root || _nativeId != appId || now >= _nextNativeRead)
                {
                    _nativeRoot = root; _nativeId = appId.Value; _nextNativeRead = now + 2000;
                    _nativeProfile = SteamLauncherProfiles.ReadNative(root, appId.Value);
                }
                return _lease.Select(appId, account.Value, _nativeProfile, now);
            }
            var file = Path.Combine(Path.GetDirectoryName(steam)!, "userdata", account.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), "config", "shortcuts.vdf");
            if (_file != file || now >= _nextRead)
            {
                _nextRead = now + 2000;
                var written = File.GetLastWriteTimeUtc(file);
                if (_file != file || written != _written || _bytes is null)
                {
                    _profile = null;
                    _parsedId = 0;
                    _bytes = null;
                    _shortcuts.Reset();
                    _file = file;
                    _written = written;
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (stream.Length is > 0 and <= SteamShortcuts.MaxBytes)
                    {
                        var bytes = new byte[(int)stream.Length];
                        stream.ReadExactly(bytes);
                        if (stream.ReadByte() == -1) _bytes = bytes;
                    }
                }
            }
            if (_parsedId != appId || _profile is null)
            {
                _parsedId = appId.Value;
                _profile = SteamShortcuts.Pointer(_shortcuts.Find(_bytes, appId.Value));
            }
            return _lease.Select(appId, account.Value, _profile, now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        { return _lease.Select(null, 0, null, Environment.TickCount64); }
    }
}
