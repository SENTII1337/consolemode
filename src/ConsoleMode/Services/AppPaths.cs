using System.Text.Json;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json.Serialization;

namespace ConsoleMode.Services;

public static class AppLog
{
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            // DataDir is empty until AppPaths.Initialize; early crashes still need a log.
            var dir = !string.IsNullOrEmpty(AppPaths.DataDir) ? AppPaths.DataDir : AppPaths.ResolveDataDir(AppPaths.ResolveExeDir());
            var path = Path.Combine(dir, "consolemode.log");
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}";
            lock (Gate)
            {
                try { LogFile.Append(path, line); }
                catch (DirectoryNotFoundException)
                {
                    Directory.CreateDirectory(dir);
                    LogFile.Append(path, line);
                }
            }
        }
        catch
        {
            // logging must never throw
        }
    }
}

public static class JsonUtil
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };
}

public static class AppPaths
{
    public static string ExeDir { get; private set; } = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    public static string DataDir { get; private set; } = "";
    public static string ToolsDir { get; private set; } = "";
    public static string RtssCliPath { get; private set; } = "";
    public static string ConfigPath { get; private set; } = "";
    public static string BackupMonitorConfig { get; private set; } = "";
    public static string BackupMonitorMeta { get; private set; } = "";
    public static string BackupAudioFile { get; private set; } = "";
    /// <summary>What the running console session changed; left behind only when it never got to its restore.</summary>
    public static string SessionJournalFile { get; private set; } = "";
    public static string BackupRtssFpsFile { get; private set; } = "";
    public static string MonitorModesCacheFile { get; private set; } = "";
    public static string IconPath { get; private set; } = "";

    /// <summary>Dropped next to the exe by the installer; its absence means the portable build.</summary>
    public const string InstalledMarker = AppPackaging.InstalledMarker;

    /// <summary>Installed via setup: data lives in %LOCALAPPDATA%\ConsoleMode instead of next to the exe.</summary>
    public static bool IsInstalled => Package == AppPackage.Installed;
    internal static AppPackage Package { get; private set; }

    public static string ResolveExeDir()
    {
        // Single-file extract goes to %TEMP%\.net — use the real exe's folder.
        var processPath = Environment.ProcessPath;
        return !string.IsNullOrWhiteSpace(processPath)
            ? Path.GetDirectoryName(processPath) ?? ""
            : AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public static string ResolveDataDir(string exeDir) => ResolveDataDir(exeDir, AppPackaging.Detect(exeDir));

    private static string ResolveDataDir(string exeDir, AppPackage package) =>
        package == AppPackage.Installed
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ConsoleMode")
            : PortableProfiles.DirectoryFor(Path.Combine(exeDir, "ConsoleMode_Data"), Native.WindowsSession.UserSid);

    public static void Initialize()
    {
        ExeDir = ResolveExeDir();
        Package = AppPackaging.Detect(ExeDir);
        DataDir = ResolveDataDir(ExeDir, Package);
        ToolsDir = Path.Combine(DataDir, "tools");
        if (IsInstalled) Directory.CreateDirectory(DataDir);
        else
        {
            DataDir = PortableProfiles.Prepare(Path.Combine(ExeDir, "ConsoleMode_Data"), Native.WindowsSession.UserSid,
                PortableProfiles.Fallback(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ExeDir),
                path => Native.PortableProfileDirectory.Ensure(path, Native.WindowsSession.UserSid));
            PortableProfiles.Migrate(Path.Combine(ExeDir, "ConsoleMode_Data"), DataDir, OwnedPortableFile);
        }
        RtssCliPath = EmbeddedFiles.ResolveRtssCli(ToolsDir, ExeDir);

        ConfigPath = Path.Combine(DataDir, "config.json");
        BackupMonitorConfig = Path.Combine(DataDir, "backup_monitores.cfg");
        BackupMonitorMeta = Path.Combine(DataDir, "backup_monitores_meta.json");
        BackupAudioFile = Path.Combine(DataDir, "backup_audio.txt");
        SessionJournalFile = Path.Combine(DataDir, "session.json");
        BackupRtssFpsFile = Path.Combine(DataDir, "backup_rtss_fps.json");
        MonitorModesCacheFile = Path.Combine(DataDir, "monitor_modes_cache.json");

        IconPath = EmbeddedFiles.ExtractIcon(Path.Combine(DataDir, "icon.ico")) ?? FirstExisting(
            Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico"),
            Path.Combine(ExeDir, "assets", "icon.ico"),
            Path.Combine(ExeDir, "icon.ico"));

        // Files the PowerShell 1.x build left next to the exe (portable only).
        if (IsInstalled) return;
        MigrateLegacy(ExeDir, "config.json", ConfigPath);
        foreach (var file in new[] { "backup_monitores.cfg", "backup_monitores_meta.json", "backup_audio.txt", "backup_rtss_fps.json" })
        {
            MigrateLegacy(ExeDir, file, Path.Combine(DataDir, file));
        }
    }

    public static bool HasRtssCli => EmbeddedFiles.IsVerifiedCli(RtssCliPath);

    private static bool OwnedPortableFile(string path)
    {
        try
        {
            var owner = new FileInfo(path).GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
            return owner?.Value == Native.WindowsSession.UserSid;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SystemException) { return false; }
    }

    private static string FirstExisting(params string[] paths)
    {
        foreach (var p in paths)
        {
            if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) return p;
        }
        return paths[0];
    }

    private static void MigrateLegacy(string exeDir, string name, string dest)
    {
        var src = Path.Combine(exeDir, name);
        if (File.Exists(src) && !File.Exists(dest) && OwnedPortableFile(src))
        {
            try { File.Move(src, dest); } catch { /* ignore */ }
        }
    }
}
