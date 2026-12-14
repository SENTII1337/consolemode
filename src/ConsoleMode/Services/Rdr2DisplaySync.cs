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
            if (File.Exists(_journalPath) && !RestoreCore(ReadBackup())) throw new Rdr2SettingsException("Rdr2AlreadyRunning");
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
            WriteBackup(backup, overwrite: false); // durable before touching the game's configuration
            try
            {
                RequireStopped();
                RecoveryFile.WriteText(_settingsPath, prepared, RecoveryFile.JournalBytes);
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
            // Write the durable request once. A restart or another retry while the
            // game is open must not keep replacing and flushing the same file.
            if (!backup.RestoreRequested)
            {
                backup.RestoreRequested = true;
                WriteBackup(backup);
            }
            return RestoreCore(backup);
        }
    }

    public bool TryPendingRestore()
    {
        lock (_gate)
        {
            if (!File.Exists(_journalPath)) return true;
            var backup = ReadBackup();
            return !backup.RestoreRequested || RestoreCore(backup);
        }
    }

    private bool RestoreCore(VideoBackup backup)
    {
        if (isGameRunning()) return false;
        var restored = Rdr2VideoSettings.Restore(ReadSettings(), backup.OriginalVideo);
        if (isGameRunning()) return false;
        RecoveryFile.WriteText(_settingsPath, restored, RecoveryFile.JournalBytes);
        File.Delete(_journalPath); // a failed write/deletion always leaves a retryable backup
        return true;
    }

    private string ReadSettings()
    {
        if (!File.Exists(_settingsPath)) throw new Rdr2SettingsException("Rdr2SettingsMissing");
        return ReadVideoFile(_settingsPath);
    }

    internal static string ReadVideoFile(string path)
    {
        try { return RecoveryFile.ReadText(path, RecoveryFile.JournalBytes); }
        catch (RecoveryFile.TooLargeException ex) { throw new Rdr2SettingsException("Rdr2SettingsInvalid", ex); }
    }

    private void RequireStopped()
    {
        if (isGameRunning()) throw new Rdr2SettingsException("Rdr2AlreadyRunning");
    }

    private VideoBackup ReadBackup()
    {
        try
        {
            var backup = JsonSerializer.Deserialize<VideoBackup>(ReadVideoFile(_journalPath), Options);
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

    private void WriteBackup(VideoBackup backup, bool overwrite = true) =>
        RecoveryFile.WriteText(_journalPath, JsonSerializer.Serialize(backup, Options), RecoveryFile.JournalBytes, overwrite);

    private sealed class VideoBackup
    {
        public int Version { get; set; } = 1;
        public string SettingsPath { get; set; } = "";
        public string OriginalVideo { get; set; } = "";
        public bool RestoreRequested { get; set; }
    }
}
