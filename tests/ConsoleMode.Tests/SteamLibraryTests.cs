using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SteamLibraryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ConsoleMode.Games.").FullName;
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string Manifest(int id, string name, int state = 4) => $$"""
        "AppState"
        {
            "appid" "{{id}}"
            "name" "{{name}}"
            "installdir" "game{{id}}"
            "StateFlags" "{{state}}"
            "LastPlayed" "1725032222"
            "InstalledDepots" { "42" { "name" "wrong" } }
        }
        """;

    private string Install(string root, int id, string name)
    {
        Directory.CreateDirectory(Path.Combine(root, "steamapps", "common", "game" + id));
        var file = Path.Combine(root, "steamapps", $"appmanifest_{id}.acf");
        File.WriteAllText(file, Manifest(id, name));
        return file;
    }

    private void Index(params string[] libraries)
    {
        var index = string.Join(" ", libraries.Select(path => $"\"path\" \"{path.Replace("\\", "\\\\")}\""));
        Directory.CreateDirectory(Path.Combine(_root, "steamapps"));
        File.WriteAllText(Path.Combine(_root, "steamapps", "libraryfolders.vdf"), index);
    }

    [Fact]
    public void Move_uninstall_and_update_are_rechecked_without_reusing_a_stale_item()
    {
        var old = Path.Combine(_root, "old");
        var moved = Path.Combine(_root, "new");
        Index(old, _root, old);
        var file = Install(old, 42, "First");
        var game = Assert.Single(SteamLibrary.Read(_root, default));
        Assert.Equal(42, game.AppId);
        Assert.Equal(game, SteamLibrary.FindInstalled(_root, 42));
        File.Delete(file);
        Install(moved, 42, "Updated");
        Assert.Null(SteamLibrary.FindInstalled(_root, 42));
        Assert.Empty(SteamLibrary.Read(_root, default));
        Index(old, moved);
        var updated = Assert.Single(SteamLibrary.Read(_root, default));
        Assert.Equal(game.AppId, updated.AppId);
        Assert.NotEqual(game.InstallFolder, updated.InstallFolder);
        Assert.Equal(updated, SteamLibrary.FindInstalled(_root, 42));
        Assert.Equal("Updated", updated.Name);
        Directory.Delete(Path.Combine(moved, "steamapps", "common", "game42"));
        Assert.Empty(SteamLibrary.Read(_root, default));
    }

    [Fact]
    public void Ignore_duplicates_broken_manifests_mismatched_ids_and_uninstalled_apps()
    {
        var other = Path.Combine(_root, "other");
        Index(_root, other);
        Install(_root, 1, "First \\\"quoted\\\"");
        Install(other, 1, "Duplicate");
        File.WriteAllText(Install(_root, 2, "Broken"), Manifest(2, "Broken")[..^1]);
        File.WriteAllText(Install(_root, 3, "Mismatch"), Manifest(42, "Mismatch"));
        File.WriteAllText(Install(_root, 4, "Gone"), Manifest(4, "Gone", 1));
        File.WriteAllText(Install(_root, 5, "Uninstalling"), Manifest(5, "Uninstalling", 2052));
        File.WriteAllText(Install(_root, 6, "Unsafe"), Manifest(6, "Unsafe").Replace("game6", ".."));
        File.WriteAllText(Install(_root, 7, "Too big"), new string('a', SteamMetadata.MaxManifestBytes + 1));
        Install(other, 8, "Żółć");
        var games = SteamLibrary.Read(_root, default);
        Assert.Equal(2, games.Count);
        Assert.Equal("First \"quoted\"", games.Single(g => g.AppId == 1).Name);
        Assert.Contains(games, game => game.Name == "Żółć");
    }

    [Fact]
    public void Metadata_lookups_never_fall_back_to_the_working_directory()
    {
        var relative = "cm-library-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(relative);
        try
        {
            Install(relative, 42, "Wrong copy");
            File.WriteAllText(Path.Combine(relative, "steamapps", "libraryfolders.vdf"), "index");
            Assert.Null(SteamMetadata.FindName(relative, 42));
            Assert.Null(SteamMetadata.ReadLibraryIndex(relative));
            Assert.Null(SteamLibrary.FindInstalled(relative, 42));
            Assert.Empty(SteamLibrary.Read(relative, default));
        }
        finally { Directory.Delete(relative, recursive: true); }
    }

    [Fact]
    public void An_invalid_install_folder_is_rejected_and_an_unrelated_timestamp_is_ignored()
    {
        File.WriteAllText(Install(_root, 4, "Misleading"), Manifest(4, "Misleading").Replace("game4", "game4 "));
        File.WriteAllText(Install(_root, 5, "Other"), Manifest(5, "Other").Replace("1725032222", "-1"));
        var item = Assert.Single(SteamLibrary.Read(_root, default));
        Assert.Equal(5, item.AppId);
        Assert.Equal(item, SteamLibrary.FindInstalled(_root, 5));
    }

    [Fact]
    public void Cancellation_is_observed_before_scanning()
    {
        Install(_root, 4, "Game");
        Assert.Throws<OperationCanceledException>(() => SteamLibrary.Read(_root, new CancellationToken(true)));
    }
}
