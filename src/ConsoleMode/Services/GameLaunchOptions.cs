using ConsoleMode.Models;

namespace ConsoleMode.Services;

internal static class GameLaunchOptions
{
    internal const int MaxArguments = 512;

    internal static string? Arguments(string? raw) =>
        raw is { Length: > 0 and <= MaxArguments } && !raw.Any(char.IsControl)
        && !string.IsNullOrWhiteSpace(raw) ? raw.Trim() : null;

    // Steamworks ISteamApps.GetLaunchCommandLine. Only an explicit local
    // profile can add an argument, and only to its own numeric Steam ID.
    internal static string? Target(LibraryGame game, GameProfile? profile)
    {
        if (game.AppId <= 0 || profile is null || GameKey.From(profile) != GameKey.Steam(game.AppId)
            || Arguments(profile.LaunchArguments) is not { } args) return game.LaunchUri;
        return $"{game.LaunchUri}//{Uri.EscapeDataString(args)}/";
    }

    internal static GameProfile? Inherit(GameProfile saved, string field) =>
        Create(GameKey.From(saved), saved.Name, field == "mode" ? null : saved.Mode,
            field == "hdr" ? null : saved.Hdr, field == "fps" ? null : saved.FpsLimit,
            field == "audio" ? null : saved.AudioDeviceId, saved.AudioDeviceName,
            field == "args" ? null : saved.LaunchArguments);

    /// <summary>Null is inheritance. Explicit HDR off and an unlimited FPS cap
    /// are real overrides. Resetting the last one removes the profile.</summary>
    internal static GameProfile? Create(GameKey id, string name, SavedDisplayMode? mode, bool? hdr, int? fps,
        string? outputId, string? outputName, string? arguments)
    {
        if (id == GameKey.None) return null;
        var audio = string.IsNullOrWhiteSpace(outputId) ? null : outputId;
        var profile = new GameProfile
        {
            SteamAppId = id.SteamAppId, ExecutableId = id.ExecutableId, Name = name,
            Mode = mode is not null && GameDisplayMode.Valid(mode) ? mode : null,
            Hdr = hdr, FpsLimit = fps is >= 0 ? fps : null,
            AudioDeviceId = audio, AudioDeviceName = audio is null ? null : outputName,
            LaunchArguments = Arguments(arguments)
        };
        return GameProfiles.IsEmpty(profile) ? null : profile;
    }
}
