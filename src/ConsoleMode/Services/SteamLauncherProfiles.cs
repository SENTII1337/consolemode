namespace ConsoleMode.Services;

/// <summary>Installed Steam editions that can hand off to CDPR's desktop launcher.</summary>
internal static class SteamLauncherProfiles
{
    internal static bool Supported(uint appId) => appId is 1091500 or 292030;

    internal static LauncherPointerProfile? ReadNative(string? root, uint appId)
    {
        if (!Supported(appId) || SteamLibrary.FindInstalled(root, (int)appId)?.InstallFolder is not { } folder) return null;
        var candidates = appId == 1091500
            ? new[] { "bin/x64/Cyberpunk2077.exe" }
            : new[] { "bin/x64/witcher3.exe", "bin/x64_dx12/witcher3.exe" };
        foreach (var relative in candidates)
        {
            var executable = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(executable)) return new(executable, folder);
        }
        return null;
    }
}
