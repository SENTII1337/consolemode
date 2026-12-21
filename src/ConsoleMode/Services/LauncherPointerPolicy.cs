namespace ConsoleMode.Services;

internal static class LauncherPointerPolicy
{
    // Only known desktop launchers receive automatic mouse mode. Games never match by substring.
    internal static bool IsLauncher(string? process) => process?.ToLowerInvariant() is
        "galaxyclient" or "redlauncher" or "redprelauncher" or "launcher" or "goggalaxy";

    internal static bool IsOwnedImage(string image, string executable, string directory, string? sharedRedLauncher = null)
    {
        var normalized = image.Replace('/', '\\');
        var name = normalized[(normalized.LastIndexOf('\\') + 1)..];
        if (!IsLauncher(name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name)) return false;
        if (string.Equals(normalized, executable.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase)) return true;
        // CDPR also installs one per-user REDlauncher outside the selected game's folder.
        // An unrelated recipe or a same-named executable elsewhere must never opt in.
        var selected = executable.Replace('/', '\\');
        selected = selected[(selected.LastIndexOf('\\') + 1)..].ToLowerInvariant();
        if (selected is "galaxyclient.exe" or "goggalaxy.exe" or "redlauncher.exe" or "redprelauncher.exe" or "cyberpunk2077.exe" or "witcher3.exe"
            && name.Equals("REDlauncher.exe", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(sharedRedLauncher)
            && string.Equals(normalized, sharedRedLauncher.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase)) return true;
        var folder = directory.Replace('/', '\\').TrimEnd('\\');
        return folder.Length > 3 && normalized.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)
            && name.ToLowerInvariant() is "redlauncher.exe" or "redprelauncher.exe";
    }

}
