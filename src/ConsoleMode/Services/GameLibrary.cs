using System.Globalization;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

// Keep the old JSON block readable across upgrades and downgrades. There is
// no game catalog or launch path here. Only the history preference is active.
internal static class GameLibrary
{
    private const int MaxShortcuts = 512;
    private const int MaxFavorites = 4096;

    private static GameShortcut? Shortcut(GameShortcut? shortcut)
    {
        if (shortcut?.Target is not { Length: > 0 and <= 128 } url
            || SteamMetadata.DisplayName(shortcut.Name) is not { } name) return null;
        const string playnite = "playnite://playnite/start/";
        var target = url.EndsWith('/') ? url[..^1] : url;
        if (target.StartsWith(playnite, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParseExact(target.AsSpan(playnite.Length), "D", out var guid) && guid != Guid.Empty)
            return new(name, $"{playnite}{guid:D}");
        foreach (var prefix in new[] { "steam://run/", "steam://rungameid/" })
        {
            if (target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(target.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && id > 0) return new(name, $"steam://run/{id}");
        }
        return null;
    }

    internal static LibraryPreferences Normalize(LibraryPreferences? settings) => new()
    {
        Favorites = (settings?.Favorites ?? []).Where(key => key is { Length: > 0 and <= 160 })
            .Distinct(StringComparer.Ordinal).Take(MaxFavorites).ToList(),
        Shortcuts = (settings?.Shortcuts ?? []).Select(Shortcut).OfType<GameShortcut>()
            .DistinctBy(shortcut => shortcut.Target).Take(MaxShortcuts).ToList(),
        Sort = settings?.Sort is "recent" or "favorites" ? settings.Sort : "name",
        // Retired opening pages must not change the default launcher or trigger a scan.
        StartPage = "home",
        HistoryEnabled = settings?.HistoryEnabled == true
    };
}
