using System.Globalization;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

internal sealed record LibraryGame(string Key, string Name, int AppId = 0, string? Manifest = null,
    long LastPlayed = 0, Guid? PlayniteId = null, string? CustomId = null, string? InstallFolder = null)
{
    internal string? LaunchUri => AppId > 0 ? $"steam://run/{AppId}"
        : PlayniteId is { } id && id != Guid.Empty ? $"playnite://playnite/start/{id:D}" : null;

    internal string HistoryKey => CustomId is null ? Key : "exe:" + Key[(Key.LastIndexOf(':') + 1)..];

    internal static LibraryGame? Custom(CustomAppEntry app, string name)
    {
        var key = GameKey.Program(CustomApp.CleanPath(app.Path));
        return key.IsProgram ? new($"app:{app.Id}:{key.ExecutableId}", name, CustomId: app.Id) : null;
    }
}

internal enum GamePhase { Launching, Running, Stopped, Unconfirmed }

/// <summary>Steam launch requests are asynchronous. A missing registry read
/// cannot prove either launch or exit. Updates can restart the game briefly.</summary>
internal sealed class LibraryPlayback(LibraryGame game, long requestedAt)
{
    private int _absences;
    internal LibraryGame Game { get; } = game;
    internal GamePhase Phase { get; private set; } = GamePhase.Launching;

    internal GamePhase Observe(int? runningId, long now)
    {
        if (Phase is GamePhase.Stopped or GamePhase.Unconfirmed) return Phase;
        if (runningId == Game.AppId && Game.AppId > 0)
        {
            _absences = 0;
            Phase = GamePhase.Running;
        }
        else if (Phase == GamePhase.Launching && now - requestedAt >= 90_000) Phase = GamePhase.Unconfirmed;
        else if (Phase == GamePhase.Running)
        {
            if (runningId is null) _absences = 0;
            else if (++_absences >= 2) Phase = GamePhase.Stopped;
        }
        return Phase;
    }
}

internal static class GameLibrary
{
    internal const int MaxShortcuts = 512;
    internal const int MaxFavorites = 4096;

    // Parse the one opt-in InternetShortcut value and reconstruct the URI from
    // typed IDs. Never execute the .url file, an icon, or an embedded command.
    internal static LibraryGame? Import(string? content, string name)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > 16384) return null;
        var section = false;
        string? link = null;
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim().TrimStart('\ufeff');
            if (line.StartsWith('[')) section = line.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
            else if (section && line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
            {
                if (link is not null) return null;
                link = line[4..].Trim();
            }
        }
        return link is null ? null : Shortcut(new(name, link));
    }

    internal static LibraryGame? Shortcut(GameShortcut? shortcut)
    {
        if (shortcut?.Target is not { Length: > 0 and <= 128 } url
            || SteamMetadata.DisplayName(shortcut.Name) is not { } name) return null;
        const string playnite = "playnite://playnite/start/";
        var target = url.EndsWith('/') ? url[..^1] : url;
        if (target.StartsWith(playnite, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParseExact(target.AsSpan(playnite.Length), "D", out var guid) && guid != Guid.Empty)
            return new($"playnite:{guid:D}", name, PlayniteId: guid);
        foreach (var prefix in new[] { "steam://run/", "steam://rungameid/" })
        {
            if (target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(target.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && id > 0) return new($"steam:{id}", name, id);
        }
        return null;
    }

    internal static LibraryPreferences Normalize(LibraryPreferences? settings) => new()
    {
        Favorites = (settings?.Favorites ?? []).Where(key => key is { Length: > 0 and <= 160 })
            .Distinct(StringComparer.Ordinal).Take(MaxFavorites).ToList(),
        Shortcuts = (settings?.Shortcuts ?? []).Select(Shortcut).OfType<LibraryGame>()
            .DistinctBy(game => game.Key).Take(MaxShortcuts)
            .Select(game => new GameShortcut(game.Name, game.LaunchUri!)).ToList(),
        Sort = settings?.Sort is "recent" or "favorites" ? settings.Sort : "name",
        StartPage = StartPage(settings?.StartPage),
        HistoryEnabled = settings?.HistoryEnabled == true
    };

    internal static string StartPage(string? page, bool needsAttention = false) =>
        !needsAttention && page is "library" or "favorites" ? page : "home";

    internal static LibraryGame[] View(IEnumerable<LibraryGame> games, LibraryPreferences preferences,
        string? query, bool onlyFavorites, IReadOnlyDictionary<string, long>? played = null)
    {
        var favorites = preferences.Favorites.ToHashSet(StringComparer.Ordinal);
        var search = query?.Trim();
        var visible = games.DistinctBy(game => game.Key)
            .Where(game => !onlyFavorites || favorites.Contains(game.Key))
            .Where(game => string.IsNullOrEmpty(search) || game.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        long Rank(LibraryGame game) => preferences.Sort switch
        {
            "recent" => Math.Max(game.LastPlayed, played?.GetValueOrDefault(game.HistoryKey) ?? 0),
            "favorites" => favorites.Contains(game.Key) ? 1 : 0,
            _ => 0
        };
        return visible.OrderByDescending(Rank).ThenBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(game => game.Key, StringComparer.Ordinal).ToArray();
    }
}
