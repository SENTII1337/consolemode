using System.Text.Json;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>One writer for the UI, setup and migration. Never promote corrupt JSON to
/// the last good copy or silently replace a file we lacked permission to read.</summary>
internal sealed class ConfigStore(string path, JsonSerializerOptions options, Action<string> log)
{
    private readonly object _gate = new();
    private string? _lastJson;
    private bool _invalid;
    private Exception? _readFailure;

    public AppConfig Load(int currentVersion) => Load(currentVersion, out _);

    public AppConfig Load(int currentVersion, out string? warningKey)
    {
        lock (_gate)
        {
            warningKey = null;
            _lastJson = null;
            _invalid = false;
            _readFailure = null;
            try
            {
                var json = File.ReadAllText(path);
                var config = Parse(json);
                _lastJson = json;
                return config;
            }
            catch (FileNotFoundException) { return new AppConfig(); }
            catch (JsonException)
            {
                _invalid = true;
                log("Configuração: arquivo inválido, tentando a cópia anterior");
                try
                {
                    var previous = Parse(File.ReadAllText(path + ".bak"));
                    previous.ConfirmedSetup = "";
                    warningKey = "ConfigBackupLoaded";
                    return previous;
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
            warningKey = "ConfigDefaultsLoaded";
            return new AppConfig { Version = currentVersion };
        }
    }

    public void Save(AppConfig config)
    {
        lock (_gate)
        {
            if (_readFailure is not null) throw new IOException(_readFailure.Message, _readFailure);
            var json = JsonSerializer.Serialize(config, options);
            if (json == _lastJson && File.Exists(path)) return;
            var backup = _invalid ? path + ".invalid-" + Guid.NewGuid().ToString("N") : path + ".bak";
            AtomicFile.WriteText(path, json, flushToDisk: false, backupPath: backup);
            _invalid = false;
            _lastJson = json;
        }
    }

    private AppConfig Parse(string json)
    {
        var config = JsonSerializer.Deserialize<AppConfig>(json, options) ?? throw new JsonException();
        config.FocusMonitor ??= "";
        config.HideMonitors ??= [];
        config.HideMonitors.RemoveAll(string.IsNullOrWhiteSpace);
        config.CustomApps ??= [];
        config.CustomApps.RemoveAll(app => app is null || string.IsNullOrWhiteSpace(app.Id));
        foreach (var app in config.CustomApps)
        {
            app.Arguments ??= "";
            app.WatchProcess ??= "";
        }
        config.GameProfiles ??= [];
        config.GameProfiles.RemoveAll(profile => profile is null);
        foreach (var profile in config.GameProfiles) profile.Name ??= "";
        config.Tv ??= new();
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
