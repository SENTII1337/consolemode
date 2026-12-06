using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>
/// Owns one persisted video backup independently of the display journal. A pending restore survives
/// a desktop return, app shutdown or crash while RDR2 is still writing its settings.
/// </summary>
public sealed class Rdr2DisplaySync(string settingsPath, string journalPath, Func<bool> isGameRunning)
{
    private readonly object _gate = new();
    private readonly string _settingsPath = Path.GetFullPath(settingsPath);
    private readonly string _journalPath = Path.GetFullPath(journalPath);
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public bool HasBackup { get { lock (_gate) return File.Exists(_journalPath); } }

    public bool IsRestorePending
    {
        get { lock (_gate) return File.Exists(_journalPath) && ReadBackup().RestoreRequested; }
    }

    /// <summary>Preflight before any TV/display changes; never edits a running game's file.</summary>
    public void ValidateForStart()
    {
        lock (_gate)
        {
            RequireStopped();
            if (File.Exists(_journalPath) && !RestoreCore()) throw new Rdr2SettingsException("Rdr2AlreadyRunning");
            _ = Rdr2VideoSettings.CaptureVideo(ReadSettings());
        }
    }

    public void Prepare(int width, int height, int frequency)
    {
        lock (_gate)
        {
            RequireStopped();
            // Do not replace the only copy of the PC configuration, including on duplicate starts.
            if (File.Exists(_journalPath)) throw new Rdr2SettingsException("Rdr2SettingsInvalid");
            var current = ReadSettings();
            var original = Rdr2VideoSettings.CaptureVideo(current);
            var prepared = Rdr2VideoSettings.Apply(current, width, height, frequency);
            RequireStopped();
            var backup = new VideoBackup { SettingsPath = _settingsPath, OriginalVideo = original };
            WriteBackup(backup); // durable before touching the game's configuration
            try
            {
                RequireStopped();
                AtomicWrite(_settingsPath, prepared);
            }
            catch
            {
                backup.RestoreRequested = true;
                WriteBackup(backup);
                throw;
            }
        }
    }

    /// <returns>False while waiting for the game to close; true once no backup remains.</returns>
    public bool RequestRestore()
    {
        lock (_gate)
        {
            if (!File.Exists(_journalPath)) return true;
            var backup = ReadBackup();
            backup.RestoreRequested = true;
            WriteBackup(backup);
            return RestoreCore();
        }
    }

    public bool TryPendingRestore()
    {
        lock (_gate)
        {
            if (!File.Exists(_journalPath)) return true;
            return !ReadBackup().RestoreRequested || RestoreCore();
        }
    }

    private bool RestoreCore()
    {
        if (isGameRunning()) return false;
        var backup = ReadBackup();
        var restored = Rdr2VideoSettings.Restore(ReadSettings(), backup.OriginalVideo);
        if (isGameRunning()) return false;
        AtomicWrite(_settingsPath, restored);
        File.Delete(_journalPath); // a failed write/deletion always leaves a retryable backup
        return true;
    }

    private string ReadSettings()
    {
        if (!File.Exists(_settingsPath)) throw new Rdr2SettingsException("Rdr2SettingsMissing");
        return File.ReadAllText(_settingsPath);
    }

    private void RequireStopped()
    {
        if (isGameRunning()) throw new Rdr2SettingsException("Rdr2AlreadyRunning");
    }

    private VideoBackup ReadBackup()
    {
        try
        {
            var backup = JsonSerializer.Deserialize<VideoBackup>(File.ReadAllText(_journalPath), Options);
            if (backup is null || backup.Version != 1 || string.IsNullOrWhiteSpace(backup.OriginalVideo)
                || !string.Equals(Path.GetFullPath(backup.SettingsPath), _settingsPath, StringComparison.OrdinalIgnoreCase))
                throw new Rdr2SettingsException("Rdr2SettingsInvalid");
            // A malformed or unrelated journal must never become a write to another file.
            Rdr2VideoSettings.ValidateVideoBackup(backup.OriginalVideo);
            return backup;
        }
        catch (JsonException ex) { throw new Rdr2SettingsException("Rdr2SettingsInvalid", ex); }
        catch (ArgumentException ex) { throw new Rdr2SettingsException("Rdr2SettingsInvalid", ex); }
    }

    private void WriteBackup(VideoBackup backup) => AtomicWrite(_journalPath, JsonSerializer.Serialize(backup, Options));

    private static void AtomicWrite(string path, string content)
    {
        var temporary = path + ".consolemode.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(content);
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private sealed class VideoBackup
    {
        public int Version { get; set; } = 1;
        public string SettingsPath { get; set; } = "";
        public string OriginalVideo { get; set; } = "";
        public bool RestoreRequested { get; set; }
    }
}
