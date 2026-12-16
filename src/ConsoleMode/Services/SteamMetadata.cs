using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace ConsoleMode.Services;

/// <summary>Optional local Steam data. A large, incomplete or inaccessible file in
/// one library must not block names from other libraries or the cached covers.</summary>
internal static class SteamMetadata
{
    internal const int MaxIndexBytes = 2 * 1024 * 1024;
    internal const int MaxManifestBytes = 256 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    // A cached Steam location may now point at an offline share or mapped drive.
    // Reject UNC (including mixed separators) before calling any filesystem API.
    internal static bool Local([NotNullWhen(true)] string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl) || !Path.IsPathFullyQualified(path)
            || path.Length >= 2 && path[0] is '\\' or '/' && path[1] is '\\' or '/') return false;
        if (!OperatingSystem.IsWindows()) return true;
        if (!char.IsAsciiLetter(path[0]) || path[1] != ':') return false;
        try { return new DriveInfo(Path.GetPathRoot(path)!).DriveType is DriveType.Fixed or DriveType.Removable; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    internal static string? ReadLibraryIndex(string root) => Local(root)
        ? ReadFile(Path.Combine(root, "steamapps", "libraryfolders.vdf"), MaxIndexBytes) : null;

    internal static string? FindName(string root, int appId)
    {
        if (appId <= 0 || !Local(root)) return null;
        var file = $"appmanifest_{appId}.acf";
        string? ReadName(string library) =>
            DisplayName(GameProfiles.ParseManifestName(ReadFile(Path.Combine(library, "steamapps", file), MaxManifestBytes)));

        if (ReadName(root) is { } primary) return primary;
        foreach (var library in GameProfiles.ParseLibraryPaths(ReadLibraryIndex(root)).Take(64))
        {
            if (!Local(library) || library.Equals(root, StringComparison.OrdinalIgnoreCase)) continue;
            if (ReadName(library) is { } name) return name;
        }
        return null;
    }

    internal static string? DisplayName(string? raw)
    {
        if (raw is null || raw.Length > 512) return null;
        var name = raw.Trim();
        return name.Length > 0 && !name.Any(char.IsControl) ? name : null;
    }

    internal static string? ReadFile(string path, int limit)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = stream.Length;
            if (length <= 0 || length > limit) return null;
            var bytes = GC.AllocateUninitializedArray<byte>((int)length);
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) return null; // Grew while being read.
            return Utf8.GetString(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
