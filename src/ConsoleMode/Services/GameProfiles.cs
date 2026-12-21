using System.Text.RegularExpressions;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

public enum GameChange { None, Started, Ended, Switched }

internal sealed record SavedProfileChoice(GameKey Key, GameProfile Saved, string DisplayName);

[Flags]
internal enum ProfileFields { None = 0, Mode = 1, Hdr = 2, Fps = 4, Audio = 8 }

/// <summary>
/// Pure rules for per-game profiles (issue #69): noticing when a game starts or closes,
/// keeping the list, finding a game's name, and the one-line summary the settings show.
/// </summary>
public static partial class GameProfiles
{
    // The initial zero means we haven't touched RTSS. A global cap may still be active.
    internal static bool NeedsLimit(GameBaseline before, int requested) =>
        before.FpsLimit != requested || !before.HadSessionLimit && requested == 0;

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
        if (fields.HasFlag(ProfileFields.Mode)) before.AppliedMode = profile.Mode;
        if (fields.HasFlag(ProfileFields.Hdr)) before.AppliedHdr = profile.Hdr;
        if (fields.HasFlag(ProfileFields.Fps)) before.AppliedLimit = profile.FpsLimit;
        if (fields.HasFlag(ProfileFields.Audio)) before.AppliedOutput = profile.AudioDeviceId;
        before.Overrides |= fields;
        return fields;
    }

    internal static ProfileFields StillOwned(GameBaseline before, DisplayReading? current, int limit, string? output)
    {
        var fields = before.Overrides;
        if (current is null || current.Mode.Key != before.AppliedMode?.Key) fields &= ~ProfileFields.Mode;
        if (current is null || current.Hdr != before.AppliedHdr) fields &= ~ProfileFields.Hdr;
        if (limit != before.AppliedLimit) fields &= ~ProfileFields.Fps;
        if (output != before.AppliedOutput) fields &= ~ProfileFields.Audio;
        return fields;
    }

    /// <summary>What happened between two reads of Steam's running game. An unknown read (null) changes nothing.</summary>
    public static GameChange Change(int previous, int? current) =>
        Change(GameKey.Steam(previous), current.HasValue ? GameKey.Steam(current.Value) : null);

    internal static GameChange Change(GameKey previous, GameKey? current)
    {
        if (current is not { } now || now == previous) return GameChange.None;
        if (previous == GameKey.None) return GameChange.Started;
        return now == GameKey.None ? GameChange.Ended : GameChange.Switched;
    }

    public static GameProfile? Find(IEnumerable<GameProfile>? profiles, int appId) =>
        Find(profiles, GameKey.Steam(appId));

    internal static GameProfile? Find(IEnumerable<GameProfile>? profiles, GameKey game) =>
        game == GameKey.None ? null : profiles?.FirstOrDefault(p => GameKey.From(p) == game);

    // Use the same first matching record as Find. Put a distinguishing label
    // first so it survives truncation on a TV. Never display executable hashes.
    internal static SavedProfileChoice[] SettingsChoices(IEnumerable<GameProfile> profiles,
        Func<int, string> steamName, string unnamed)
    {
        if (profiles is ICollection<GameProfile> { Count: 0 }) return [];
        var choices = profiles.Select(p => new SavedProfileChoice(GameKey.From(p), p, p.Name.Trim()))
            .Where(item => item.Key != GameKey.None).DistinctBy(item => item.Key).ToArray();
        var groups = choices.Select((choice, index) => (choice, index))
            .GroupBy(item => item.choice.DisplayName, StringComparer.CurrentCultureIgnoreCase);
        foreach (var group in groups)
        {
            if (group.Key.Length > 0 && !group.Skip(1).Any()) continue;
            var ordinal = 0;
            foreach (var (choice, index) in group.OrderBy(item => item.choice.Key.ExecutableId, StringComparer.Ordinal))
            {
                var prefix = choice.Key.IsProgram ? $"#{++ordinal}" : steamName(choice.Key.SteamAppId);
                var title = choice.DisplayName.Length > 0 ? choice.DisplayName : choice.Key.IsProgram ? unnamed : "";
                choices[index] = choice with { DisplayName = title.Length > 0 ? $"{prefix} · {title}" : prefix };
            }
        }
        return choices;
    }

    /// <summary>The list with this game's profile added or replaced, sorted by name.</summary>
    public static List<GameProfile> Upsert(IEnumerable<GameProfile>? profiles, GameProfile profile)
    {
        var key = GameKey.From(profile);
        if (key == GameKey.None) return [.. profiles ?? []];
        return [.. Remove(profiles, key).Append(profile).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public static List<GameProfile> Remove(IEnumerable<GameProfile>? profiles, int appId) =>
        Remove(profiles, GameKey.Steam(appId));

    internal static List<GameProfile> Remove(IEnumerable<GameProfile>? profiles, GameKey game) =>
        [.. (profiles ?? []).Where(p => game == GameKey.None || GameKey.From(p) != game)];

    /// <summary>The game can exit while the menu is open or during a display query.
    /// An unknown game is safe to ignore on a tick, but cannot authorize an edit.</summary>
    internal static bool CanEdit(GameKey selected, GameKey tracked, Func<GameKey?> live) =>
        selected != GameKey.None && selected == tracked && live() == selected;

    internal static GameProfile? Capture(GameKey selected, GameKey tracked, Func<GameKey?> live, Func<GameProfile> read)
    {
        if (!CanEdit(selected, tracked, live)) return null;
        var profile = read();
        return GameKey.From(profile) == selected && live() == selected ? profile : null;
    }

    /// <summary>Whether a profile would change anything at all.</summary>
    public static bool IsEmpty(GameProfile profile) =>
        profile.Mode is null && profile.Hdr is null && profile.FpsLimit is null
        && string.IsNullOrWhiteSpace(profile.AudioDeviceId) && string.IsNullOrWhiteSpace(profile.LaunchArguments);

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
            parts.Add(mode.Frequency > 0 ? mode.Label : $"{mode.Width} × {mode.Height}");
        else if (profile.Mode is { Frequency: > 0 } rate) parts.Add(rate.Label);
        if (profile.Hdr is { } hdr) parts.Add(hdr ? hdrOn : hdrOff);
        if (profile.FpsLimit is { } fps) parts.Add(fps > 0 ? $"{fps} FPS" : noLimit);
        if (!string.IsNullOrWhiteSpace(profile.AudioDeviceName)) parts.Add(profile.AudioDeviceName!);
        return parts.Count == 0 ? nothing : string.Join("  ·  ", parts);
    }

    private static string Unescape(string value) => value.Replace("\\\\", "\\").Replace("\\\"", "\"");
}
