using System.Text.RegularExpressions;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

public enum GameChange { None, Started, Ended, Switched }

[Flags]
internal enum ProfileFields { None = 0, Mode = 1, Hdr = 2, Fps = 4, Audio = 8 }

/// <summary>
/// Pure rules for the per-game profiles (issue #69): noticing when a Steam game starts or closes,
/// keeping the list, finding a game's name, and the one-line summary the settings show.
/// </summary>
public static partial class GameProfiles
{
    /// <summary>Track only requested settings with a usable original. Re-saving a
    /// profile must not lose the old undo information while a game is running.</summary>
    internal static ProfileFields Track(GameBaseline before, GameProfile profile)
    {
        var fields = ProfileFields.None;
        if (before.Mode is { Width: > 0, Height: > 0 } && profile.Mode is { } mode && GameDisplayMode.Valid(mode))
            fields |= ProfileFields.Mode;
        if (before.Hdr.HasValue && profile.Hdr.HasValue) fields |= ProfileFields.Hdr;
        if (profile.FpsLimit is >= 0) fields |= ProfileFields.Fps;
        if (!string.IsNullOrWhiteSpace(profile.AudioDeviceId) && before.AudioDefaults is
            { Console.Length: > 0, Multimedia.Length: > 0, Communications.Length: > 0 })
            fields |= ProfileFields.Audio;
        before.Overrides |= fields;
        return fields;
    }

    /// <summary>What happened between two reads of Steam's running game. An unknown read (null) changes nothing.</summary>
    public static GameChange Change(int previous, int? current)
    {
        if (current is not { } now || now == previous) return GameChange.None;
        if (previous == 0) return GameChange.Started;
        return now == 0 ? GameChange.Ended : GameChange.Switched;
    }

    public static GameProfile? Find(IEnumerable<GameProfile>? profiles, int appId) =>
        appId <= 0 || profiles is null ? null : profiles.FirstOrDefault(p => p.SteamAppId == appId);

    /// <summary>The list with this game's profile added or replaced, sorted by name.</summary>
    public static List<GameProfile> Upsert(IEnumerable<GameProfile>? profiles, GameProfile profile) =>
        [.. (profiles ?? []).Where(p => p.SteamAppId != profile.SteamAppId).Append(profile)
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];

    public static List<GameProfile> Remove(IEnumerable<GameProfile>? profiles, int appId) =>
        [.. (profiles ?? []).Where(p => p.SteamAppId != appId)];

    /// <summary>The game can exit while the menu is open or during a display query.
    /// An unknown Steam read is safe to ignore on a tick, but cannot authorize an edit.</summary>
    internal static bool CanEdit(int selected, int tracked, Func<int?> live) =>
        selected > 0 && selected == tracked && live() == selected;

    internal static GameProfile? Capture(int selected, int tracked, Func<int?> live, Func<GameProfile> read)
    {
        if (!CanEdit(selected, tracked, live)) return null;
        var profile = read();
        return profile.SteamAppId == selected && live() == selected ? profile : null;
    }

    /// <summary>Whether a profile would change anything at all.</summary>
    public static bool IsEmpty(GameProfile profile) =>
        profile.Mode is null && profile.Hdr is null && profile.FpsLimit is null && string.IsNullOrWhiteSpace(profile.AudioDeviceId);

    [GeneratedRegex("\"name\"\\s+\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex NameLine();

    [GeneratedRegex("\"path\"\\s+\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex PathLine();

    /// <summary>The game's name from its steamapps/appmanifest_ID.acf, or null.</summary>
    public static string? ParseManifestName(string? acf)
    {
        if (string.IsNullOrWhiteSpace(acf)) return null;
        var match = NameLine().Match(acf);
        var name = match.Success ? Unescape(match.Groups["v"].Value).Trim() : "";
        return name.Length > 0 ? name : null;
    }

    /// <summary>Every Steam library folder listed in libraryfolders.vdf.</summary>
    public static List<string> ParseLibraryPaths(string? vdf)
    {
        if (string.IsNullOrWhiteSpace(vdf)) return [];
        return [.. PathLine().Matches(vdf).Select(m => Unescape(m.Groups["v"].Value)).Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>"3840 × 2160 @ 120 Hz · HDR on · 60 FPS · LG TV": only what the profile changes.</summary>
    public static string Summary(GameProfile profile, string hdrOn, string hdrOff, string noLimit, string nothing)
    {
        var parts = new List<string>();
        if (profile.Mode is { Width: > 0, Height: > 0 } mode)
            parts.Add(mode.Frequency > 0 ? $"{mode.Width} × {mode.Height} @ {mode.Frequency} Hz" : $"{mode.Width} × {mode.Height}");
        if (profile.Hdr is { } hdr) parts.Add(hdr ? hdrOn : hdrOff);
        if (profile.FpsLimit is { } fps) parts.Add(fps > 0 ? $"{fps} FPS" : noLimit);
        if (!string.IsNullOrWhiteSpace(profile.AudioDeviceName)) parts.Add(profile.AudioDeviceName!);
        return parts.Count == 0 ? nothing : string.Join("  ·  ", parts);
    }

    private static string Unescape(string value) => value.Replace("\\\\", "\\").Replace("\\\"", "\"");
}
