using System.Globalization;
using System.Text;

namespace ConsoleMode.Services;

internal sealed record SteamInstallation(int AppId, string Name, string InstallFolder);

/// <summary>On-demand, read-only snapshot. An app manifest is metadata, never
/// a source of executable paths, command-line options or shell commands.</summary>
internal static class SteamLibrary
{
    private const int MaxManifests = 16_384;
    private const int MaxLibraries = 64;

    internal static List<SteamInstallation> Read(string? root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!SteamMetadata.Local(root)) return [];
        var index = SteamMetadata.ReadLibraryIndex(root);
        var libraries = GameProfiles.ParseLibraryPaths(index).Prepend(root)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxLibraries);
        var games = new Dictionary<int, SteamInstallation>();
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

    internal static SteamInstallation? FindInstalled(string? root, int id)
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

    private static SteamInstallation? ReadGame(string file, int id)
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
        return new(id, name, Path.Combine(Path.GetDirectoryName(file)!, "common", folder));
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
}
