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

    internal bool IsGameRunning => isGameRunning();

    public bool Prepare(int width, int height, int frequency, DisplayRate? exactRate = null)
    {
        lock (_gate)
        {
            RequireStopped();
            // Do not replace the only copy of the PC configuration, including on duplicate starts.
            if (File.Exists(_journalPath)) throw new Rdr2SettingsException("Rdr2SettingsInvalid");
            var current = ReadSettings();
            var prepared = Rdr2VideoSettings.Apply(current, width, height, frequency, exactRate);
            if (prepared == current) return false;
            RequireStopped();
            var backup = new VideoBackup
            {
                Version = 2,
                SettingsPath = _settingsPath,
                OriginalVideo = Rdr2VideoSettings.CaptureVideo(current),
                AppliedVideo = Rdr2VideoSettings.CaptureVideo(prepared)
            };
            WriteBackup(backup, overwrite: false); // durable before touching the game's configuration
            try
            {
                WriteIfUnchanged(current, prepared);
                return true;
            }
            catch (Exception ex)
            {
                // A failed precondition means no replacement was attempted. Even a value that
                // happens to match our proposed mode belongs to the player in this case.
                if (ex is Rdr2SettingsException) backup.AppliedVideo = backup.OriginalVideo;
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
        var current = ReadSettings();
        var restored = Rdr2VideoSettings.Restore(current, backup.OriginalVideo, backup.AppliedVideo);
        if (isGameRunning()) return false;
        if (restored != current) WriteIfUnchanged(current, restored);
        File.Delete(_journalPath); // a failed write/deletion always leaves a retryable backup
        return true;
    }

    // Refuse to create a missing file or overwrite a concurrent save. Permit atomic replacement.
    private void WriteIfUnchanged(string expected, string replacement)
    {
        using var stream = File.Open(_settingsPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        // Preserve the original BOM and encoding. Never turn invalid bytes into replacement characters.
        if (stream.Length > RecoveryFile.JournalBytes) throw new RecoveryFile.TooLargeException();
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        if (reader.ReadToEnd() != expected) throw new Rdr2SettingsException("Rdr2SettingsChanged");
        var encoding = reader.CurrentEncoding;
        var bytes = encoding.GetBytes(replacement);
        if (bytes.Length + encoding.Preamble.Length > RecoveryFile.JournalBytes) throw new RecoveryFile.TooLargeException();
        RequireStopped();
        AtomicFile.Write(_settingsPath, target =>
        {
            target.Write(encoding.Preamble);
            target.Write(bytes);
        }, requireExisting: true);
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
            if (backup is null || backup.Version is not (1 or 2) || string.IsNullOrWhiteSpace(backup.OriginalVideo)
                || !string.Equals(Path.GetFullPath(backup.SettingsPath), _settingsPath, StringComparison.OrdinalIgnoreCase))
                throw new Rdr2SettingsException("Rdr2SettingsInvalid");
            // A malformed or unrelated journal must never become a write to another file.
            Rdr2VideoSettings.ValidateVideoBackup(backup.OriginalVideo);
            if (backup.Version == 2)
                Rdr2VideoSettings.ValidateVideoBackup(backup.AppliedVideo ?? throw new Rdr2SettingsException("Rdr2SettingsInvalid"));
            else backup.AppliedVideo = null;
            return backup;
        }
        catch (JsonException ex) { throw new Rdr2SettingsException("Rdr2SettingsInvalid", ex); }
        catch (ArgumentException ex) { throw new Rdr2SettingsException("Rdr2SettingsInvalid", ex); }
    }

    private void WriteBackup(VideoBackup backup, bool overwrite = true) =>
        RecoveryFile.WriteText(_journalPath, JsonSerializer.Serialize(backup, Options), RecoveryFile.JournalBytes, overwrite);

    private sealed class VideoBackup
    {
        public int Version { get; set; }
        public string? AppliedVideo { get; set; }
        public string SettingsPath { get; set; } = "";
        public string OriginalVideo { get; set; } = "";
        public bool RestoreRequested { get; set; }
    }
}
