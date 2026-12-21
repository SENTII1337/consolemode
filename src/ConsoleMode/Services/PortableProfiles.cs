namespace ConsoleMode.Services;

/// <summary>Separate configuration and restore journals in a shared portable folder.</summary>
internal static class PortableProfiles
{
    internal static string DirectoryFor(string root, string sid) =>
        Path.Combine(root, "users", SessionIdentity.Suffix(sid, 0)[..^2]);

    internal static string Prepare(string root, string sid, string fallback, Action<string> protect)
    {
        var target = DirectoryFor(root, sid);
        try { protect(target); return target; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // FAT/exFAT and read-only media cannot protect a shared per-user folder.
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }

    internal static string Fallback(string localData, string executableFolder)
    {
        var identity = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(executableFolder).ToUpperInvariant())));
        return Path.Combine(localData, "ConsoleModePortable", identity);
    }

    internal static void Migrate(string root, string target, Func<string, bool> ownedByCurrentUser)
    {
        Directory.CreateDirectory(target);
        var marker = Path.Combine(target, "profile-migrated");
        if (File.Exists(marker)) return;
        // Never import another Windows user's profile or turn an imported journal into our recovery.
        string[] names = ["config.json", "library-history.json", "backup_monitores.cfg",
            "backup_monitores_meta.json", "backup_audio.txt", "backup_rtss_fps.json",
            "session.json", "power-plan.json", "rdr2_video_backup.json", "monitor_modes_cache.json",
            "hdr_backup.json", "vrr_backup.json", "focus_mode_backup.json", "display-trial.json",
            "cursor-hidden", "adbkey.pem"];
        foreach (var name in names)
        {
            var source = Path.Combine(root, name);
            var destination = Path.Combine(target, name);
            if (!File.Exists(source) || File.Exists(destination) || !ownedByCurrentUser(source)) continue;
            try { File.Copy(source, destination, overwrite: false); }
            catch (IOException) when (File.Exists(destination)) { }
        }
        // Original files stay intact, allowing recovery and a return to the previous version.
        File.WriteAllText(marker, "1");
    }
}
