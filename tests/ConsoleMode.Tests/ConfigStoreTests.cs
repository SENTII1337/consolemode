using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-settings-").FullName;
    private string PathName => Path.Combine(_dir, "config.json");
    private readonly List<string> _log = [];
    private ConfigStore Open() => new(PathName, new JsonSerializerOptions(JsonSerializerDefaults.Web), _log.Add);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_missing_file_starts_fresh_even_after_an_intentional_reset()
    {
        File.WriteAllText(PathName + ".bak", """{"appLanguage":"fr-FR"}""");
        Assert.Empty(Open().Load(2).AppLanguage);
        Assert.False(File.Exists(PathName));
        Assert.Empty(_log);
    }

    [Fact]
    public void A_repeated_save_does_not_replace_the_last_good_settings()
    {
        var store = Open();
        store.Save(new AppConfig { AppLanguage = "pl-PL" });
        var next = new AppConfig { AppLanguage = "fr-FR" };
        store.Save(next);
        store.Save(next);
        var reopened = Open();
        reopened.Save(reopened.Load(2));
        Assert.Contains("pl-PL", File.ReadAllText(PathName + ".bak"));
        Assert.Equal("fr-FR", reopened.Load(2).AppLanguage);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"appLanguage\":\"pl-")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"gameProfiles\":5}")]
    public void A_bad_file_is_preserved_and_the_previous_copy_survives_repair(string invalid)
    {
        const string previous = """{"version":2,"appLanguage":"pl-PL","futureKey":42,"confirmedSetup":"tv|current"}""";
        File.WriteAllText(PathName + ".bak", previous);
        File.WriteAllText(PathName, invalid);
        var store = Open();
        var config = store.Load(2, out var warning);
        Assert.Equal("ConfigBackupLoaded", warning);
        Assert.Empty(config.ConfirmedSetup);
        Assert.Equal("pl-PL", config.AppLanguage);
        Assert.Equal(invalid, File.ReadAllText(PathName));
        config.AppLanguage = "fr-FR";
        store.Save(config);
        Assert.Equal(previous, File.ReadAllText(PathName + ".bak"));
        Assert.Equal(invalid, File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, "*.invalid-*"))));
        Assert.Equal(42, Open().Load(2).OtherSettings!["futureKey"].GetInt32());
        Assert.Equal("fr-FR", Open().Load(2).AppLanguage);
    }

    [Fact]
    public void A_broken_primary_and_backup_do_not_trigger_automatic_migration()
    {
        File.WriteAllText(PathName, "bad");
        File.WriteAllText(PathName + ".bak", "bad too");
        Assert.Equal(2, Open().Load(2, out var warning).Version);
        Assert.Equal("ConfigDefaultsLoaded", warning);
        Assert.Equal("bad", File.ReadAllText(PathName));
    }

    [Fact]
    public void Unreadable_settings_are_not_replaced_by_defaults()
    {
        File.WriteAllText(PathName, """{"version":2,"appLanguage":"pl-PL"}""");
        var store = Open();
        using (File.Open(PathName, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Equal(2, store.Load(2).Version);
        Assert.Throws<IOException>(() => store.Save(new AppConfig()));
        var config = store.Load(2);
        Assert.Equal("pl-PL", config.AppLanguage);
        config.AppLanguage = "fr-FR";
        store.Save(config);
        Assert.Equal("fr-FR", Open().Load(2).AppLanguage);
    }

    [Fact]
    public void Null_entries_and_monitor_names_that_only_differ_in_case_are_safe()
    {
        File.WriteAllText(PathName, """
            {
              "focusMonitor":null, "hideMonitors":[null," ", "pc"], "tv":null, "fpsOverlayLayout":null,
              "gameProfiles":[null, {"steamAppId":7,"name":null}],
              "customApps":[null, {"id":null,"path":"a.exe"},{"id":"1","path":"b.exe","arguments":null}],
              "monitorModes":{"TV":{"width":1280},"tv":{"width":3840},"pc":null}
            }
            """);
        var config = Open().Load(2);
        Assert.Equal("|current", config.SetupKey);
        Assert.Equal(["pc"], config.HideMonitors);
        Assert.NotNull(config.Tv);
        Assert.NotNull(config.FpsOverlayLayout);
        Assert.Equal("", Assert.Single(config.GameProfiles).Name);
        Assert.Equal("", Assert.Single(config.CustomApps).Arguments);
        Assert.Single(config.MonitorModes);
        Assert.Equal(3840, config.MonitorModes["Tv"].Width);
        Assert.Empty(_log);
    }

    [Fact]
    public void Failed_replacement_leaves_no_temporary_files_and_preserves_the_original()
    {
        File.WriteAllText(PathName, "original");
        File.WriteAllText(PathName + ".tmp", "unrelated");
        Assert.ThrowsAny<IOException>(() => AtomicFile.WriteText(PathName, "replacement", overwrite: false));
        Assert.Equal("original", File.ReadAllText(PathName));
        Assert.Equal("unrelated", File.ReadAllText(PathName + ".tmp"));
        Assert.Equal(2, Directory.GetFiles(_dir).Length);
    }
}
