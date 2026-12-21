using System.Globalization;
using System.Text;

namespace ConsoleMode.Services;

/// <summary>On-demand, read-only snapshot. An app manifest is metadata, never
/// a source of executable paths, command-line options or shell commands.</summary>
internal static class SteamLibrary
{
    internal const int MaxCoverBytes = 4 * 1024 * 1024;
    private const int MaxManifests = 16_384;
    private const int MaxLibraries = 64;

    internal static List<LibraryGame> Read(string? root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!SteamMetadata.Local(root)) return [];
        var index = SteamMetadata.ReadLibraryIndex(root);
        var libraries = GameProfiles.ParseLibraryPaths(index).Prepend(root)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxLibraries);
        var games = new Dictionary<int, LibraryGame>();
        var inspected = 0;
        foreach (var library in libraries)
        {
            token.ThrowIfCancellationRequested();
            if (!SteamMetadata.Local(library)) continue;
            try
            {
                var apps = Path.Combine(library, "steamapps");
                foreach (var file in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                {
                    token.ThrowIfCancellationRequested();
                    if (++inspected > MaxManifests) return [.. games.Values];
                    var stem = Path.GetFileNameWithoutExtension(file);
                    if (stem.Length <= 12 || !int.TryParse(stem.AsSpan(12), NumberStyles.None,
                        CultureInfo.InvariantCulture, out var id) || id <= 0 || games.ContainsKey(id)) continue;
                    if (ReadGame(file, id) is { } game) games.Add(id, game);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // A disconnected or unreadable drive must not hide another library.
            }
        }
        return [.. games.Values];
    }

    internal static bool Installed(LibraryGame game) => game.Manifest is null ||
        SteamMetadata.Local(game.Manifest) && ReadGame(game.Manifest, game.AppId) is not null;

    internal static LibraryGame? FindInstalled(string? root, int id)
    {
        if (id <= 0 || !SteamMetadata.Local(root)) return null;
        foreach (var library in GameProfiles.ParseLibraryPaths(SteamMetadata.ReadLibraryIndex(root)).Prepend(root)
                     .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxLibraries))
        {
            if (!SteamMetadata.Local(library)) continue;
            try
            {
                if (ReadGame(Path.Combine(library, "steamapps", $"appmanifest_{id}.acf"), id) is { } game) return game;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        return null;
    }

    private static LibraryGame? ReadGame(string file, int id)
    {
        if (SteamMetadata.ReadFile(file, SteamMetadata.MaxManifestBytes) is not { } text
            || Fields(text) is not { } fields
            || !int.TryParse(fields.GetValueOrDefault("appid"), NumberStyles.None, CultureInfo.InvariantCulture, out var app)
            || app != id || !int.TryParse(fields.GetValueOrDefault("StateFlags"), NumberStyles.None,
                CultureInfo.InvariantCulture, out var state)
            || (state & 4) == 0 || (state & (1 | 2048)) != 0
            || SteamMetadata.DisplayName(fields.GetValueOrDefault("name")) is not { } name
            || fields.GetValueOrDefault("installdir") is not { } folder
            || SteamMetadata.DisplayName(folder) != folder || folder.EndsWith('.')
            || folder.IndexOfAny(['/', '\\', ':']) >= 0
            || !Directory.Exists(Path.Combine(Path.GetDirectoryName(file)!, "common", folder))) return null;
        long.TryParse(fields.GetValueOrDefault("LastPlayed"), NumberStyles.None, CultureInfo.InvariantCulture, out var played);
        return new($"steam:{id}", name, id, file, LastPlayed: played <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? played : 0,
            InstallFolder: Path.Combine(Path.GetDirectoryName(file)!, "common", folder));
    }

    // Only top-level AppState scalar fields count. VDF sub-objects may also
    // contain names and IDs. Ignore a half-written manifest until refresh.
    private static Dictionary<string, string>? Fields(string text)
    {
        var i = 0;
        void Space()
        {
            while (i < text.Length)
            {
                if (char.IsWhiteSpace(text[i]) || text[i] == '\ufeff') { i++; continue; }
                if (text[i] != '/' || i + 1 == text.Length || text[i + 1] != '/') return;
                while (i < text.Length && text[i] != '\n') i++;
            }
        }
        string? Quoted()
        {
            Space();
            if (i == text.Length || text[i++] != '"') return null;
            var start = i;
            StringBuilder? unescaped = null;
            while (i < text.Length)
            {
                var c = text[i++];
                if (c == '"') return unescaped is null ? text[start..(i - 1)] :
                    unescaped.Append(text, start, i - 1 - start).ToString();
                if (c != '\\' || i == text.Length || text[i] is not ('\\' or '"')) continue;
                unescaped ??= new();
                unescaped.Append(text, start, i - 1 - start).Append(text[i++]);
                start = i;
            }
            return null;
        }

        if (!string.Equals(Quoted(), "AppState", StringComparison.OrdinalIgnoreCase)) return null;
        Space();
        if (i == text.Length || text[i++] != '{') return null;
        var depth = 1;
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (depth > 0)
        {
            Space();
            if (i == text.Length) return null;
            if (text[i] == '}') { depth--; i++; continue; }
            if (Quoted() is not { } key) return null;
            Space();
            if (i == text.Length) return null;
            if (text[i] == '{')
            {
                if (++depth > 32) return null;
                i++;
                continue;
            }
            if (Quoted() is not { } value || depth == 1 && !fields.TryAdd(key, value)) return null;
        }
        Space();
        return i == text.Length ? fields : null;
    }

    // Reuse Steam's local cache. No new files or requests. Only ask about
    // visible covers, including Steam's older flat cache layout.
    internal static string? Cover(string? root, int id)
    {
        if (id <= 0 || !SteamMetadata.Local(root)) return null;
        try
        {
            var preferred = SteamArt.CoverPath(root, id);
            var flat = Path.Combine(root, "appcache", "librarycache", $"{id}_{SteamArt.CoverFile}");
            if (Usable(preferred)) return preferred;
            if (Usable(flat)) return flat;
            var folder = Path.GetDirectoryName(preferred)!;
            var capsule = Path.Combine(folder, "library_capsule.jpg");
            if (Usable(capsule)) return capsule;
            foreach (var directory in Directory.EnumerateDirectories(folder).Take(16))
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                var candidate = Path.Combine(directory, SteamArt.CoverFile);
                if (Usable(candidate)) return candidate;
                capsule = Path.Combine(directory, "library_capsule.jpg");
                if (Usable(capsule)) return capsule;
            }
            var header = Path.Combine(folder, "header.jpg");
            if (Usable(header)) return header;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return null;

        static bool Usable(string file) => new FileInfo(file) is { Exists: true, Length: > 0 and <= MaxCoverBytes };
    }
}
