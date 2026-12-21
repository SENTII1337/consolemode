using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
        if (!key.IsProgram) return null;
        // Multiple games may use the same GalaxyClient.exe. Keep their library history separate.
        var identity = string.IsNullOrEmpty(app.Name) && string.IsNullOrEmpty(app.WorkingDirectory)
            ? key.ExecutableId : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                CustomApp.CleanPath(app.Path).ToUpperInvariant() + "\0" + app.Arguments + "\0" + app.WorkingDirectory)));
        return new($"app:{app.Id}:{identity}", name, CustomId: app.Id);
    }
}

internal enum GamePhase { Launching, Running, Stopped, Unconfirmed }

/// <summary>Steam launch requests are asynchronous. A missing registry read
/// cannot prove either launch or exit. Updates can restart the game briefly.</summary>
internal sealed class LibraryPlayback(LibraryGame game, long requestedAt, Func<bool>? clientRunning = null)
{
    private const int TimeoutMs = 90_000;
    private int _idle, _other;
    private long _lastMatch = requestedAt, _nextCheck;
    private bool _client;
    internal LibraryGame Game { get; } = game;
    internal GamePhase Phase { get; private set; } = GamePhase.Launching;

    // Display lookup is asynchronous. A new game can start while it runs.
    internal bool MayReopen(Func<int?> read) => Phase == GamePhase.Stopped && read() == 0;

    internal int? CheckedId(int? runningId, long now)
    {
        // A crashed client can leave RunningAppID populated. Recheck only
        // during a matching library launch, on the existing session tick.
        if (runningId == Game.AppId && clientRunning is not null)
        {
            if (now >= _nextCheck)
            {
                try { _client = clientRunning(); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    _client = false;
                }
                _nextCheck = now + (_client ? 30_000 : 5_000);
            }
            if (!_client) runningId = null;
        }
        return runningId;
    }

    internal GamePhase Observe(int? runningId, long now)
    {
        if (Phase is GamePhase.Stopped or GamePhase.Unconfirmed) return Phase;
        runningId = CheckedId(runningId, now);
        if (runningId == Game.AppId && Game.AppId > 0)
        {
            _idle = _other = 0;
            _lastMatch = now;
            Phase = GamePhase.Running;
        }
        else if (Phase == GamePhase.Launching && now - _lastMatch >= TimeoutMs) Phase = GamePhase.Unconfirmed;
        else if (Phase == GamePhase.Running)
        {
            _idle = runningId == 0 ? _idle + 1 : 0;
            _other = runningId is > 0 ? _other + 1 : 0;
            if (_idle >= 2) Phase = GamePhase.Stopped;
            else if (_other >= 2 || now - _lastMatch >= TimeoutMs) Phase = GamePhase.Unconfirmed;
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
        var search = new ConsoleSearch(query);
        var visible = games.DistinctBy(game => game.Key)
            .Where(game => !onlyFavorites || favorites.Contains(game.Key))
            .Where(game => search.Matches(game.Name));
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
