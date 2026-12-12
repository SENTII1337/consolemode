using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>The ControlFS installer of one release: what to download and the SHA-256 it must have.</summary>
public sealed record ControlFsSetup(string Version, string Url, string Name, string Digest, long Size);

/// <summary>
/// Picks the ControlFS installer out of GitHub's list of its releases. Pure, so the rules are tested: only a
/// published release, only the x64 setup, only with GitHub's SHA-256 digest and only from that repository's
/// own downloads. Anything else is not installed from the menu (the download page opens instead).
/// </summary>
public static class ControlFsRelease
{
    public const string Repository = "nextestudios/ControlFS";
    public const string SetupAssetName = "ControlFS-Setup-x64.exe";
    public const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";

    /// <summary>The setup of the newest published release (GitHub lists them newest first), or null.</summary>
    public static ControlFsSetup? Pick(JsonElement releases)
    {
        if (releases.ValueKind != JsonValueKind.Array) return null;
        foreach (var release in releases.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object) continue;
            if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) continue;
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) continue;
            foreach (var asset in assets.EnumerateArray())
            {
                if (!string.Equals(ReleaseAsset.Text(asset, "name"), SetupAssetName, StringComparison.OrdinalIgnoreCase)) continue;
                var tag = ReleaseAsset.Text(release, "tag_name");
                var package = ReleaseAsset.Validate(asset, Repository, tag);
                if (package is null) return null;
                return new ControlFsSetup(tag.TrimStart('v', 'V'), package.Url, package.Name, package.Digest, package.Size);
            }
        }
        return null;
    }

    public static bool IsTrustedUrl(string? url) => ReleaseAsset.IsDownload(url, Repository);
}
