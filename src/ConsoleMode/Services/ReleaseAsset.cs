using System.Runtime.InteropServices;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>Validate the repository, release tag, exact file and digest together.
/// The download URL is the GitHub release URL before any CDN redirect.</summary>
internal sealed record ReleaseAsset(string Name, string Url, string Digest, long Size)
{
    internal const long MaxBytes = 1024L * 1024 * 1024;
    internal const string AppRepository = "SENTII1337/consolemode";
    internal const string AppFeed = "https://api.github.com/repos/" + AppRepository + "/releases?per_page=15";

    internal static string? AppFile(AppPackage package, Architecture arch)
    {
        var platform = arch switch
        {
            Architecture.X64 => "x64",
            Architecture.X86 => "x86",
            Architecture.Arm64 => "arm64",
            _ => null
        };
        if (platform is null) return null;
        return package switch
        {
            AppPackage.Installed => $"ConsoleMode-Setup-{platform}.exe",
            AppPackage.Portable => $"ConsoleMode-Portable-{platform}.exe",
            // Swapping just the EXE leaves the ZIP's libraries at the old version.
            _ => null
        };
    }

    private static bool IsSegment(string value) =>
        value.Length is > 0 and <= 180 && char.IsAsciiLetterOrDigit(value[0]) && value[^1] != '.'
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+');

    internal static bool IsDownload(string? url, string repo, string? name = null, string? tag = null)
    {
        var prefix = $"https://github.com/{repo}/releases/download/";
        if (url is null || !url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var suffix = url[prefix.Length..];
        var slash = suffix.IndexOf('/');
        if (slash < 1) return false;
        var release = suffix[..slash];
        var file = suffix[(slash + 1)..];
        return IsSegment(release) && IsSegment(file) && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && (name is null || name == file) && (tag is null || release == tag);
    }

    internal static string AppPage(string tag) => IsSegment(tag)
        ? $"https://github.com/{AppRepository}/releases/tag/{tag}"
        : $"https://github.com/{AppRepository}/releases";

    internal static ReleaseAsset? PickApp(JsonElement release, AppPackage package, Architecture arch)
    {
        if (AppFile(package, arch) is not { } expected
            || release.ValueKind != JsonValueKind.Object
            || !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;
        var tag = Text(release, "tag_name");
        foreach (var asset in assets.EnumerateArray())
        {
            if (!string.Equals(Text(asset, "name"), expected, StringComparison.OrdinalIgnoreCase)) continue;
            return Validate(asset, AppRepository, tag);
        }
        return null;
    }

    internal static ReleaseAsset? Validate(JsonElement asset, string repo, string tag)
    {
        var name = Text(asset, "name");
        var url = Text(asset, "browser_download_url");
        var digest = Text(asset, "digest");
        if (!IsDownload(url, repo, name, tag) || !UpdateIntegrity.IsValidSha256Digest(digest)) return null;
        long size = 0;
        if (asset.TryGetProperty("size", out var bytes)
            && (bytes.ValueKind != JsonValueKind.Number || !bytes.TryGetInt64(out size) || size is <= 0 or > MaxBytes))
            return null;
        return new ReleaseAsset(name, url, digest, size);
    }

    internal static string Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
}
