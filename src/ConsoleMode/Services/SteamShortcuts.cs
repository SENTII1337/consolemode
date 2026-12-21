using System.Text;

namespace ConsoleMode.Services;

internal sealed record SteamShortcut(uint AppId, string Executable, string Arguments, string Directory);
internal sealed record LauncherPointerProfile(string Executable, string Directory);

internal sealed class SteamShortcutLookup
{
    private byte[]? _snapshot;
    private uint _appId;
    private SteamShortcut? _shortcut;
    private bool _cached;

    // Snapshots are immutable. Cache missing IDs too, but leave executable availability to Pointer.
    internal SteamShortcut? Find(byte[]? snapshot, uint appId)
    {
        if (_cached && _appId == appId && ReferenceEquals(_snapshot, snapshot)) return _shortcut;
        _cached = true; _appId = appId; _snapshot = snapshot;
        return _shortcut = snapshot is null ? null : SteamShortcuts.Find(snapshot, appId);
    }

    internal void Reset()
    {
        _cached = false; _snapshot = null; _shortcut = null;
    }
}

/// <summary>Galaxy can forward to an existing process before Steam records the game hand-off.</summary>
internal sealed class SteamLauncherLease
{
    private LauncherPointerProfile? _profile;
    private uint _account;
    private long _lastRunning;
    internal LauncherPointerProfile? Select(uint? appId, uint account, LauncherPointerProfile? profile, long now)
    {
        if (appId is null || account == 0 || _account != 0 && _account != account)
            _profile = null;
        _account = account;
        if (appId is > 0) { _profile = profile; _lastRunning = now; }
        else if (appId != 0 || now < _lastRunning || now - _lastRunning > 90_000) _profile = null;
        return _profile;
    }
}

/// <summary>Read-only, bounded reader for the active user's binary shortcuts.vdf. Never rewrites Steam data.</summary>
internal static class SteamShortcuts
{
    internal const int MaxBytes = 2 * 1024 * 1024;

    internal static uint? RunningId(object? value) => value switch
    {
        int id => unchecked((uint)id),
        uint id => id,
        long id when id is >= 0 and <= uint.MaxValue => (uint)id,
        string text when uint.TryParse(text, out var id) => id,
        _ => null
    };

    internal static SteamShortcut? Find(byte[] bytes, uint id)
    {
        if (id == 0 || bytes.Length is 0 or > MaxBytes) return null;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = new BinaryReader(stream, new UTF8Encoding(false, true));
            var budget = 65536;
            var root = Read(reader, 0, ref budget);
            if (stream.Position != stream.Length || !root.TryGetValue("shortcuts", out var value)
                || value is not Dictionary<string, object> entries) return null;
            SteamShortcut? result = null;
            foreach (var item in entries.Values.OfType<Dictionary<string, object>>())
            {
                if (!item.TryGetValue("appid", out var key) || key is not uint appId || appId != id) continue;
                if (result is not null || !item.TryGetValue("exe", out var exe) || exe is not string executable) return null;
                var args = item.GetValueOrDefault("LaunchOptions") as string ?? "";
                var folder = item.GetValueOrDefault("StartDir") as string ?? "";
                result = new(appId, executable, args, folder);
            }
            return result;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { return null; }
    }

    private static Dictionary<string, object> Read(BinaryReader reader, int depth, ref int budget)
    {
        if (depth > 8) throw new InvalidDataException();
        var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var type = reader.ReadByte();
            if (type == 8) return result;
            if (--budget < 0) throw new InvalidDataException();
            var name = Text(reader, 256);
            object value = type switch
            {
                0 => Read(reader, depth + 1, ref budget),
                1 => Text(reader, 32768),
                2 => reader.ReadUInt32(),
                3 or 4 or 6 => reader.ReadBytes(4),
                7 => reader.ReadUInt64(),
                _ => throw new InvalidDataException()
            };
            if (!result.TryAdd(name, value)) throw new InvalidDataException();
        }
    }

    private static string Text(BinaryReader reader, int limit)
    {
        using var buffer = new MemoryStream();
        while (buffer.Length <= limit)
        {
            var next = reader.ReadByte();
            if (next == 0) return new UTF8Encoding(false, true).GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            buffer.WriteByte(next);
        }
        throw new InvalidDataException();
    }

    internal static LauncherPointerProfile? Pointer(SteamShortcut? shortcut)
    {
        if (shortcut is null) return null;
        try
        {
            var executable = CustomApp.CleanPath(shortcut.Executable);
            var folder = Environment.ExpandEnvironmentVariables(shortcut.Directory.Trim().Trim('"'));
            if (!SteamMetadata.Local(executable) || Path.IsPathFullyQualified(folder) && !SteamMetadata.Local(folder)) return null;
            var recipe = LaunchRecipe.Create(shortcut.Executable, shortcut.Arguments, shortcut.Directory);
            if (!SteamMetadata.Local(recipe.Executable) || !SteamMetadata.Local(recipe.WorkingDirectory)) return null;
            var name = CustomApp.NormalizeProcessName(recipe.Executable).ToLowerInvariant();
            // A generic Launcher.exe in an unrelated Steam shortcut never opts itself in.
            if (name is not ("galaxyclient" or "goggalaxy" or "redlauncher" or "redprelauncher" or "cyberpunk2077" or "witcher3")) return null;
            var directory = GogLaunchMetadata.PointerDirectory(recipe.Arguments, recipe.WorkingDirectory);
            return new(recipe.Executable, directory);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.RegularExpressions.RegexMatchTimeoutException) { return null; }
    }
}
