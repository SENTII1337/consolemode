using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ConsoleMode.Services;

public sealed record UpdateInfo(string Version, string Name, string Notes, string PageUrl, string? AssetUrl, string? AssetName,
    string? AssetDigest, bool IsPrerelease, long AssetSize = 0);

public static partial class UpdateService
{
    internal static UpdateInfo? SelectRelease(JsonElement releases, string currentVersion,
        bool optedIntoPrereleases, AppPackage package, Architecture arch)
    {
        if (releases.ValueKind != JsonValueKind.Array) throw new InvalidDataException();
        var current = SemVer.Parse(currentVersion);
        // Test builds see test builds; stable builds only get them when the user opted in.
        var allowPrerelease = UpdateChannel.IncludePrereleases(current.IsPrerelease, optedIntoPrereleases);

        UpdateInfo? best = null;
        SemVer? bestVersion = null;
        foreach (var release in releases.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object
                || !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False
                || !release.TryGetProperty("prerelease", out var preview)
                || preview.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) continue;
            var tag = ReleaseAsset.Text(release, "tag_name");
            if (string.IsNullOrWhiteSpace(tag)) continue;
            var name = ReleaseAsset.Text(release, "name");
            var version = SemVer.FromRelease(tag, name);
            if (version is null || version.CompareTo(current) <= 0) continue;
            // A tag like v1.8.0-beta.2 must still respect the test channel if the
            // publisher forgot to select the prerelease checkbox on GitHub.
            var prerelease = preview.GetBoolean() || version.IsPrerelease;
            if (prerelease && !allowPrerelease) continue;
            // Samsung installations keep their fork channel; alphas remain closed to every channel.
            if (!UpdateChannel.IsOfferedLabel(version.PreLabel, current.PreLabel)) continue;
            if (bestVersion is not null && version.CompareTo(bestVersion) <= 0) continue;

            var asset = ReleaseAsset.PickApp(release, package, arch);
            best = new UpdateInfo(
                version.ToString(),
                string.IsNullOrWhiteSpace(name) ? tag : name,
                ReleaseAsset.Text(release, "body"),
                ReleaseAsset.AppPage(tag),
                asset?.Url,
                asset?.Name,
                asset?.Digest,
                prerelease,
                asset?.Size ?? 0);
            bestVersion = version;
        }

        return best;
    }

    /// <summary>Minimal semantic version: 1.3.0, 1.3.0-beta.2 (prerelease sorts below release).</summary>
    public sealed partial class SemVer : IComparable<SemVer>
    {
        private readonly int[] _core;
        private readonly string[] _pre;

        private SemVer(int[] core, string[] pre)
        {
            _core = core;
            _pre = pre;
        }

        public bool IsPrerelease => _pre.Length > 0;

        /// <summary>The first pre-release identifier ("beta" in 1.7.1-beta.2), empty for a stable version.</summary>
        public string PreLabel => _pre.Length > 0 ? _pre[0] : "";

        [GeneratedRegex(@"(\d+)\.(\d+)(?:\.(\d+))?(?:-([0-9A-Za-z.\-]+))?")]
        private static partial Regex Pattern();

        public static SemVer Parse(string text) => TryFind(text) ?? new SemVer([0, 0, 0], []);

        // Old releases were tagged "release" or "app". Use their title only when the tag
        // contains no version at all. Never replace a malformed version with a different one.
        internal static SemVer? FromRelease(string tag, string title)
        {
            var tagVersion = Pattern().Match(tag);
            return tagVersion.Success ? ReadMatch(tagVersion) : TryFind(title);
        }

        public static SemVer? TryFind(string? text) =>
            string.IsNullOrWhiteSpace(text) ? null : ReadMatch(Pattern().Match(text));

        private static SemVer? ReadMatch(Match m)
        {
            if (!m.Success) return null;
            var core = new int[3];
            for (var i = 0; i < core.Length; i++)
                if (m.Groups[i + 1].Success && !int.TryParse(m.Groups[i + 1].ValueSpan, out core[i]))
                    return null;
            var pre = m.Groups[4].Success ? m.Groups[4].Value.Split('.') : [];
            return new SemVer(core, pre);
        }

        public int CompareTo(SemVer? other)
        {
            if (other is null) return 1;
            for (var i = 0; i < 3; i++)
            {
                var c = _core[i].CompareTo(other._core[i]);
                if (c != 0) return c;
            }
            if (_pre.Length == 0 || other._pre.Length == 0) return other._pre.Length.CompareTo(_pre.Length);
            for (var i = 0; i < Math.Min(_pre.Length, other._pre.Length); i++)
            {
                var a = _pre[i];
                var b = other._pre[i];
                var c = int.TryParse(a, out var ai) && int.TryParse(b, out var bi)
                    ? ai.CompareTo(bi)
                    : string.CompareOrdinal(a, b);
                if (c != 0) return c;
            }
            return _pre.Length.CompareTo(other._pre.Length);
        }

        public override string ToString() =>
            $"{_core[0]}.{_core[1]}.{_core[2]}{(_pre.Length > 0 ? "-" + string.Join('.', _pre) : "")}";
    }
}
