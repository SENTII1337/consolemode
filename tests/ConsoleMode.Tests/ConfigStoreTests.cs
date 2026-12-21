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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Legacy_rdr2_switch_is_ignored_without_losing_other_preferences(bool enabled)
    {
        File.WriteAllText(PathName, JsonSerializer.Serialize(new { rdr2DisplaySyncEnabled = enabled,
            appLanguage = "pl-PL", menuShortcut = 0x4020 }));
        var store = Open();
        var read = store.Read(2);
        Assert.False(read.RequiresReview);
        Assert.Equal("pl-PL", read.Settings.AppLanguage);
        Assert.Equal(0x4020, read.Settings.MenuShortcut);
        store.Save(read.Settings);
        Assert.DoesNotContain("rdr2DisplaySyncEnabled", File.ReadAllText(PathName));
    }

    [Fact]
    public void Missing_settings_are_initialized_once_and_existing_files_can_migrate()
    {
        var store = Open();
        var initial = store.Read(2);
        Assert.True(initial.FirstRun);
        Assert.False(initial.RequiresReview);
        Assert.False(initial.CanSaveMigration);
        store.Save(initial.Settings);
        Assert.False(initial.AfterEdit(initial.Settings).FirstRun);
        var existing = store.Read(2);
        Assert.False(existing.FirstRun);
        Assert.False(existing.RequiresReview);
        Assert.True(existing.CanSaveMigration);
    }

    [Fact]
    public void A_recovered_launcher_cannot_start_unattended_or_replace_a_bad_file_during_migration()
    {
        File.WriteAllText(PathName, "{");
        File.WriteAllText(PathName + ".bak", """
            {"version":1,"fullscreenMode":"customApp","customAppPath":"old.exe","confirmedSetup":"tv|current"}
            """);
        var store = Open();
        var read = store.Read(2);
        Assert.False(read.FirstRun);
        Assert.True(read.RequiresReview);
        Assert.False(read.CanSaveMigration);
        Assert.Equal("customApp", read.Settings.FullscreenMode);
        Assert.Empty(read.Settings.ConfirmedSetup);
        Assert.Equal("{", File.ReadAllText(PathName));
        var changed = new AppConfig { AppLanguage = "pl-PL" };
        store.Save(changed);
        Assert.True(read.AfterEdit(changed).RequiresReview);
        Assert.False(store.Read(2).RequiresReview);
        Assert.Equal("{", File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, "*.invalid-*"))));
    }

    [Fact]
    public void Low_resource_mode_is_opt_in_for_existing_sessions_and_survives_reload()
    {
        File.WriteAllText(PathName, """{"fpsOverlay":"detailed","consoleBackground":"covers"}""");
        var store = Open();
        var settings = store.Load(2);
        Assert.False(settings.LowResourceMode);
        settings.LowResourceMode = true;
        store.Save(settings);
        var restored = Open().Load(2);
        Assert.True(restored.LowResourceMode);
        Assert.Equal(RtssOverlay.Detailed, restored.FpsOverlay);
        Assert.Equal("covers", restored.ConsoleBackground);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Same_size_external_edits_are_preserved_even_if_the_timestamp_and_ui_state_match(bool editUi)
    {
        var store = Open();
        store.Save(new AppConfig { AppLanguage = "pl-PL" });
        var config = store.Load(2);
        var time = File.GetLastWriteTimeUtc(PathName);
        var replacement = File.ReadAllText(PathName).Replace("pl-PL", "fr-FR");
        File.WriteAllText(PathName, replacement);
        File.SetLastWriteTimeUtc(PathName, time);
        if (editUi) config.AppLanguage = "de-DE";
        Assert.Throws<ConfigStore.ChangedException>(() => store.Save(config));
        Assert.Equal(replacement, File.ReadAllText(PathName));
        Assert.False(File.Exists(PathName + ".bak"));
        var reloaded = store.Load(2);
        Assert.Equal("fr-FR", reloaded.AppLanguage);
        reloaded.AppLanguage = "es-ES";
        store.Save(reloaded);
        Assert.Equal(replacement, File.ReadAllText(PathName + ".bak"));
    }

    [Fact]
    public void A_second_writer_cannot_undo_a_first_creation_or_an_intentional_reset()
    {
        var first = Open();
        var second = Open();
        var stale = second.Load(2);
        first.Save(new AppConfig { AppLanguage = "pl-PL" });
        Assert.Throws<ConfigStore.ChangedException>(() => second.Save(stale));
        Assert.Equal("pl-PL", second.Load(2).AppLanguage);
        File.Delete(PathName);
        Assert.Throws<ConfigStore.ChangedException>(() => first.Save(new AppConfig()));
        Assert.False(File.Exists(PathName));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void A_repair_by_another_editor_is_not_treated_as_the_damaged_copy()
    {
        File.WriteAllText(PathName, "broken");
        File.WriteAllText(PathName + ".bak", "{}");
        var store = Open();
        var fallback = store.Load(2);
        File.WriteAllText(PathName, """{"appLanguage":"fr-FR"}""");
        Assert.Throws<ConfigStore.ChangedException>(() => store.Save(fallback));
        Assert.Equal("fr-FR", store.Load(2).AppLanguage);
        Assert.Equal("{}", File.ReadAllText(PathName + ".bak"));
        Assert.Empty(Directory.GetFiles(_dir, "*.invalid-*"));
    }

    [Fact]
    public void Large_settings_do_not_get_loaded_or_overwritten_with_defaults()
    {
        using (var file = File.Create(PathName)) file.SetLength(ConfigStore.MaxBytes + 1);
        var store = Open();
        var read = store.Read(2);
        Assert.Equal("ConfigFileTooLarge", read.WarningKey);
        Assert.True(read.RequiresReview);
        Assert.False(read.FirstRun);
        Assert.Throws<ConfigStore.SizeException>(() => store.Save(read.Settings));
        Assert.Equal(ConfigStore.MaxBytes + 1, new FileInfo(PathName).Length);
    }

    [Fact]
    public void Size_limit_is_in_bytes_and_a_failed_save_preserves_the_original()
    {
        var store = Open();
        store.Save(new AppConfig { AppLanguage = "pl-PL" });
        var config = store.Load(2);
        config.CustomAppArguments = new string('a', ConfigStore.MaxBytes);
        Assert.Throws<ConfigStore.SizeException>(() => store.Save(config));
        Assert.Equal("pl-PL", Open().Load(2).AppLanguage);
        Assert.False(File.Exists(PathName + ".bak"));
    }

    [Fact]
    public void A_long_utf8_file_with_a_bom_compares_in_chunks_and_detects_a_changed_tail()
    {
        var text = new string('ą', 2048) + "🎮";
        var original = $$"""{"customAppArguments":"{{text}}","focusMonitor":"tv"}""";
        File.WriteAllText(PathName, original, new System.Text.UTF8Encoding(true));
        var store = Open();
        var config = store.Load(2);
        Assert.Equal(text, config.CustomAppArguments);
        File.WriteAllText(PathName, original.Replace("tv", "pc"), new System.Text.UTF8Encoding(true));
        Assert.Throws<ConfigStore.ChangedException>(() => store.Save(config));
        store.Save(store.Load(2));
        Assert.Equal("pc", Open().Load(2).FocusMonitor);
    }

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
        var read = store.Read(2);
        var config = read.Settings;
        Assert.Equal("ConfigBackupLoaded", read.WarningKey);
        Assert.True(read.RequiresReview);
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
        var read = Open().Read(2);
        Assert.Equal(2, read.Settings.Version);
        Assert.Equal("ConfigDefaultsLoaded", read.WarningKey);
        Assert.True(read.RequiresReview);
        Assert.False(read.FirstRun);
        Assert.Equal("bad", File.ReadAllText(PathName));
    }

    [Fact]
    public void Unreadable_settings_are_not_replaced_by_defaults()
    {
        File.WriteAllText(PathName, """{"version":2,"appLanguage":"pl-PL"}""");
        var store = Open();
        using (File.Open(PathName, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var read = store.Read(2);
            Assert.Equal(2, read.Settings.Version);
            Assert.True(read.RequiresReview);
            Assert.False(read.FirstRun);
        }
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

    [Fact]
    public void Only_a_real_first_run_sets_the_session_only_menu_shortcut()
    {
        var config = Open().Read(2).Settings;
        Assert.Equal(0x8020, config.MenuShortcut);
        Assert.False(config.MenuOutsideSession);
        Assert.Equal(0, config.HomeShortcut);
        File.WriteAllText(PathName, "{}");
        var old = Open().Read(2).Settings;
        Assert.Equal(0, old.MenuShortcut);
        Assert.True(old.MenuOutsideSession);
        File.WriteAllText(PathName, "broken");
        Assert.Equal(0, Open().Read(2).Settings.MenuShortcut);
    }

    [Fact]
    public void Null_launch_recipe_fields_are_normalized_before_display_and_save()
    {
        File.WriteAllText(PathName, """
            {"version":2,"customAppWorkingDirectory":null,"customApps":[
              {"id":"1","path":"game.exe","name":null,"workingDirectory":null,"arguments":null}
            ]}
            """);
        var config = Open().Read(2).Settings;
        var game = Assert.Single(config.CustomApps);
        Assert.Equal("", config.CustomAppWorkingDirectory);
        Assert.Equal("", game.Name);
        Assert.Equal("", game.WorkingDirectory);
        Assert.Equal("", game.Arguments);
    }
}
