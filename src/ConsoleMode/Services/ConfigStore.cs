using System.Text;
using System.Text.Json;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Missing settings on first use and an unreadable file both yield defaults.
/// Only the former may be initialized or used for an unattended start.</summary>
internal sealed record ConfigRead(AppConfig Settings, string? WarningKey = null, bool FirstRun = false)
{
    public bool RequiresReview => WarningKey is not null;
    public bool CanSaveMigration => !FirstRun && !RequiresReview;
    public ConfigRead AfterEdit(AppConfig settings) => new(settings, WarningKey);
}

/// <summary>One writer for the UI, setup and migration. Never promote corrupt JSON to
/// the last good copy or silently replace a file we lacked permission to read.</summary>
internal sealed class ConfigStore(string path, JsonSerializerOptions options, Action<string> log)
{
    // Measure bytes before allocating the JSON string, including for a damaged backup.
    internal const int MaxBytes = 8 * 1024 * 1024;
    internal sealed class ChangedException() : IOException(LocalizationService.Get("ConfigFileChanged"));
    internal sealed class SizeException() : IOException(LocalizationService.Get("ConfigFileTooLarge"));

    private readonly object _gate = new();
    private string? _lastJson;
    private bool _invalid;
    private Exception? _readFailure;

    public AppConfig Load(int currentVersion) => Read(currentVersion).Settings;

    public ConfigRead Read(int currentVersion)
    {
        lock (_gate)
        {
            _lastJson = null;
            _invalid = false;
            _readFailure = null;
            try
            {
                using var file = OpenSettings(path);
                _lastJson = file.ReadToEnd();
                return new ConfigRead(Parse(_lastJson));
            }
            catch (FileNotFoundException)
            {
                return new ConfigRead(new AppConfig
                {
                    MenuShortcut = ControllerShortcuts.Suggested(ShortcutSlot.Menu),
                    MenuOutsideSession = false,
                    MenuShortcutOffered = true
                }, FirstRun: true);
            }
            catch (JsonException)
            {
                _invalid = true;
                log("Configuração: arquivo inválido, tentando a cópia anterior");
                try
                {
                    using var file = OpenSettings(path + ".bak");
                    var previous = Parse(file.ReadToEnd());
                    previous.ConfirmedSetup = "";
                    return new ConfigRead(previous, "ConfigBackupLoaded");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
                {
                    log($"Configuração: cópia anterior indisponível ({ex.GetType().Name})");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _readFailure = ex;
                log($"Configuração: falha na leitura ({ex.GetType().Name})");
            }

            // Do not trigger an automatic migration of defaults on a failed read.
            var warning = _readFailure is SizeException ? "ConfigFileTooLarge" : "ConfigDefaultsLoaded";
            return new ConfigRead(new AppConfig { Version = currentVersion }, warning);
        }
    }

    public void Save(AppConfig config)
    {
        lock (_gate)
        {
            if (_readFailure is SizeException) throw new SizeException();
            if (_readFailure is not null) throw new IOException(_readFailure.Message, _readFailure);
            var json = JsonSerializer.Serialize(config, options);
            if (Encoding.UTF8.GetByteCount(json) > MaxBytes) throw new SizeException();
            if (_lastJson is null)
            {
                // A file first created by another writer is not ours to replace.
                try { AtomicFile.WriteText(path, json, flushToDisk: false, overwrite: false); }
                catch (IOException) when (File.Exists(path)) { throw new ChangedException(); }
            }
            else
            {
                // Keep the handle open across replacement. Allow renames but exclude in-place writers.
                using var current = OpenCurrent();
                if (!Matches(current, _lastJson)) throw new ChangedException();
                if (!_invalid && json == _lastJson) return;
                var backup = _invalid ? path + ".invalid-" + Guid.NewGuid().ToString("N") : path + ".bak";
                AtomicFile.WriteText(path, json, flushToDisk: false, backupPath: backup);
            }
            _invalid = false;
            _lastJson = json;
        }
    }

    private StreamReader OpenCurrent()
    {
        try { return OpenSettings(path); }
        catch (FileNotFoundException) { throw new ChangedException(); }
    }

    private static StreamReader OpenSettings(string file)
    {
        var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        try
        {
            if (stream.Length > MaxBytes) throw new SizeException();
            return new StreamReader(stream);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    // An editor can preserve both the length and timestamp. Compare the content
    // incrementally without parsing or keeping another full copy of the file.
    private static bool Matches(StreamReader reader, ReadOnlySpan<char> expected)
    {
        Span<char> buffer = stackalloc char[1024];
        int read;
        while ((read = reader.Read(buffer)) > 0)
        {
            if (!expected.StartsWith(buffer[..read])) return false;
            expected = expected[read..];
        }
        return expected.IsEmpty;
    }

    private AppConfig Parse(string json)
    {
        var config = JsonSerializer.Deserialize<AppConfig>(json, options) ?? throw new JsonException();
        // Former opt-in is obsolete. All unrelated extension keys must still round-trip.
        if (config.OtherSettings is { } extra)
            foreach (var key in extra.Keys.Where(k => k.Equals("rdr2DisplaySyncEnabled", StringComparison.OrdinalIgnoreCase)).ToArray())
                extra.Remove(key);
        config.FocusMonitor ??= "";
        config.HideMonitors ??= [];
        config.HideMonitors.RemoveAll(string.IsNullOrWhiteSpace);
        config.Library = GameLibrary.Normalize(config.Library);
        config.SessionPowerPlan = PowerPlanSession.Normalize(config.SessionPowerPlan);
        config.CustomAppWorkingDirectory ??= "";
        config.CustomApps ??= [];
        config.CustomApps.RemoveAll(app => app is null || string.IsNullOrWhiteSpace(app.Id));
        foreach (var app in config.CustomApps)
        {
            app.Name ??= "";
            app.WorkingDirectory ??= "";
            app.Arguments ??= "";
            app.WatchProcess ??= "";
        }
        config.GameProfiles ??= [];
        config.GameProfiles.RemoveAll(profile => profile is null);
        foreach (var profile in config.GameProfiles) profile.Name ??= "";
        config.Tv ??= new();
        config.Tv.SamsungProfiles = Tv.SamsungPreferences.Normalize(config.Tv.SamsungProfiles);
        config.FpsOverlayLayout ??= new();
        var modes = new Dictionary<string, SavedDisplayMode>(StringComparer.OrdinalIgnoreCase);
        if (config.MonitorModes is not null)
        {
            foreach (var (key, mode) in config.MonitorModes)
                if (!string.IsNullOrWhiteSpace(key) && mode is not null) modes[key] = mode;
        }
        config.MonitorModes = modes;
        return config;
    }
}
