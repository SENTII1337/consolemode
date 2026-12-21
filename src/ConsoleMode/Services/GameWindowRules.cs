namespace ConsoleMode.Services;

/// <summary>Classify existing Alt+Tab windows only. No process enumeration by
/// title, no launching by path, and no association from a filename alone.</summary>
internal static class GameWindowRules
{
    internal static List<SwitchWindow> Select(IEnumerable<SwitchWindow> windows,
        IEnumerable<SteamInstallation> installed, IEnumerable<string> customApps, GameKey current)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var app in customApps)
            if (Normalize(app) is { } path) known.Add(path);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in installed)
            if (game.AppId > 0 && Normalize(game.InstallFolder) is { } directory)
                folders.Add(directory);

        bool IsGame(SwitchWindow window)
        {
            if (!window.Matches(window) || Normalize(window.ExePath) is not { } path
                || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (known.Contains(path) || current.IsProgram && GameKey.Program(path) == current) return true;
            if (Path.GetFileNameWithoutExtension(path).ToUpperInvariant() is
                "LAUNCHER" or "PLAYRDR2" or "CRASHREPORTCLIENT" or "SETUP" or "UNINSTALL"
                or "STEAM" or "STEAMWEBHELPER" or "SOCIALCLUBHELPER") return false;
            // Do not match "Game 2" to "Game" or an adjacent install directory.
            for (var parent = Path.GetDirectoryName(path); !string.IsNullOrEmpty(parent); parent = Path.GetDirectoryName(parent))
                if (folders.Contains(parent)) return true;
            return false;
        }
        return windows.Where(IsGame).DistinctBy(window => window.Handle).ToList();
    }

    private static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)
            || path.Any(char.IsControl)) return null;
        try { return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException) { return null; }
    }
}

/// <summary>Keep full-menu controls and their tour available while loading.
/// In quick view require a usable result from each capability probe.</summary>
internal readonly record struct QuickMenuOptions(bool Quick, bool Display, bool Modes, bool Hdr,
    bool Outputs, int Volume)
{
    internal bool ShowMode => !Quick || Display && Modes;
    internal bool ShowHdr => !Quick || Display && Hdr;
    internal bool ShowAudio => !Quick || Outputs;
    internal bool ShowVolume => !Quick || Volume is >= 0 and <= 100;

    internal static (bool Modes, bool Audio) Probe(bool hasDisplay, bool canSwitchAudio,
        Func<bool> modes, Func<bool> outputs, Action<Exception> onFailure)
    {
        bool Available(Func<bool> probe)
        {
            try { return probe(); }
            catch (Exception ex) { onFailure(ex); return false; }
        }
        return (hasDisplay && Available(modes), canSwitchAudio && Available(outputs));
    }
}
