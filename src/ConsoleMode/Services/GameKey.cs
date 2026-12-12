using System.Security.Cryptography;
using System.Text;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>A Steam game or the verified executable of an explicitly watched program.
/// A tile ID can be reused. A process name can refer to games in different folders.</summary>
internal sealed record GameKey
{
    internal static readonly GameKey None = new(0, null);
    internal int SteamAppId { get; }
    internal string? ExecutableId { get; }
    internal bool IsProgram => ExecutableId is not null;
    internal string PickerValue => ExecutableId ?? SteamAppId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private GameKey(int steamId, string? executableId) => (SteamAppId, ExecutableId) = (steamId, executableId);

    internal static GameKey Steam(int id) => id > 0 ? new(id, null) : None;

    internal static GameKey Program(string image)
    {
        // QueryFullProcessImageName supplies the full path of a verified instance.
        // Never derive a profile from a command line or store the user's folder name.
        var path = image.Replace('/', '\\');
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || !(path.Length > 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\'
                 || path.StartsWith(@"\\", StringComparison.Ordinal))) return None;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
        return new(0, Convert.ToHexString(hash));
    }

    internal static GameKey From(GameProfile profile)
    {
        if (profile.ExecutableId is null) return Steam(profile.SteamAppId);
        return profile.SteamAppId == 0 && profile.ExecutableId is { Length: 64 } id && id.All(char.IsAsciiHexDigit)
            ? new(0, id.ToUpperInvariant()) : None;
    }

    /// <summary>A Steam ID has priority even if the game was started from a custom
    /// launcher. Missing Steam data must not replace a known running Steam profile.</summary>
    internal static GameKey? Resolve(GameKey previous, int? steamId, GameKey? program)
    {
        if (steamId is > 0) return previous.SteamAppId == steamId ? previous : Steam(steamId.Value);
        if (steamId is null && previous.SteamAppId > 0) return null;
        return program is { IsProgram: true } ? program : None;
    }

    /// <summary>During the custom restart grace period retain the settings, while live
    /// profile edits still require a verified process. Steam can take over immediately.</summary>
    internal static bool HoldForRestart(GameKey previous, GameKey? current, DateTime? missingSince) =>
        previous.IsProgram && current == None && missingSince is not null;
}
