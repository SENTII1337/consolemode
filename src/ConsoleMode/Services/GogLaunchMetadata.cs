using System.Text.Json;
using System.Text.RegularExpressions;

namespace ConsoleMode.Services;

/// <summary>Identify installed game images for a Galaxy hand-off. Never rewrites launch commands or skips mods.</summary>
internal static class GogLaunchMetadata
{
    internal static string PointerDirectory(string? arguments, string directory)
    {
        var match = Regex.Match(arguments ?? "", "(?:^|\\s)/path(?:=|\\s+)(?:\"([^\"]+)\"|(\\S+))",
            RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
        if (!match.Success) return directory;
        var path = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        var full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(directory, path));
        return SteamMetadata.Local(full) && System.IO.Directory.Exists(full) ? full : directory;
    }

    internal static string[] Discover(string executable, string? arguments, string directory)
    {
        if (!LauncherPointerPolicy.IsLauncher(CustomApp.NormalizeProcessName(executable))) return [];
        try
        {
            var match = Regex.Match(arguments ?? "", "(?:^|\\s)/path(?:=|\\s+)(?:\"([^\"]+)\"|(\\S+))",
                RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
            var roots = new[] { directory, match.Success ? match.Groups[1].Success
                ? match.Groups[1].Value : match.Groups[2].Value : "" };
            foreach (var root in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var files = Directory.EnumerateFiles(root, "goggame-*.info").Take(4).ToArray();
                if (files.Length == 0) continue;
                var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in files)
                {
                    if (new FileInfo(file).Length > 1024 * 1024) continue;
                    using var data = JsonDocument.Parse(File.ReadAllText(file));
                    foreach (var path in ParsePrimary(data.RootElement, root)) images.Add(path);
                }
                // Identify either installed renderer without selecting or changing what Galaxy launches.
                var installedGames = new List<string>();
                foreach (var relative in new[] { "bin/x64/Cyberpunk2077.exe", "bin/x64/witcher3.exe", "bin/x64_dx12/witcher3.exe" })
                {
                    var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(path)) installedGames.Add(Path.GetFullPath(path));
                }
                if (installedGames.Count > 0) return installedGames.ToArray();
                if (images.Count > 0) return images.ToArray();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or RegexMatchTimeoutException)
        { }
        return [];
    }

    private static IEnumerable<string> ParsePrimary(JsonElement data, string root)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("playTasks", out var tasks) || tasks.ValueKind != JsonValueKind.Array) yield break;
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var task in tasks.EnumerateArray())
        {
            if (task.ValueKind != JsonValueKind.Object || !task.TryGetProperty("isPrimary", out var primary)
                || primary.ValueKind != JsonValueKind.True || !task.TryGetProperty("path", out var path)
                || path.ValueKind != JsonValueKind.String || path.GetString() is not { } relative) continue;
            var image = Path.GetFullPath(Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar)));
            if (!image.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || !image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(image)
                || LauncherPointerPolicy.IsLauncher(CustomApp.NormalizeProcessName(image))) continue;
            yield return image;
        }
    }
}
