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
        Assert.Equal("steam:42", game.Key);
        Assert.Equal(1725032222L, game.LastPlayed);
        Assert.Null(SteamLibrary.Cover(_root, 42));
        Assert.True(SteamLibrary.Installed(game));
        File.Delete(file);
        Install(moved, 42, "Updated");
        Assert.False(SteamLibrary.Installed(game));
        Assert.Empty(SteamLibrary.Read(_root, default));
        Index(old, moved);
        var updated = Assert.Single(SteamLibrary.Read(_root, default));
        Assert.Equal(game.Key, updated.Key);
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
    public void Both_common_cover_layouts_are_bounded_and_do_not_need_a_network_request()
    {
        var path = SteamArt.CoverPath(_root, 17);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "example");
        Assert.Equal(path, SteamLibrary.Cover(_root, 17));
        File.Delete(path);
        var legacy = Path.Combine(_root, "appcache", "librarycache", "17_library_600x900.jpg");
        File.WriteAllText(legacy, "cover");
        Assert.Equal(legacy, SteamLibrary.Cover(_root, 17));
        using var file = File.OpenWrite(legacy);
        file.SetLength(SteamLibrary.MaxCoverBytes + 1);
        file.Close();
        Assert.Null(SteamLibrary.Cover(_root, 17));
        var hash = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!, new string('a', 40)));
        var capsule = Path.Combine(hash.FullName, "library_capsule.jpg");
        File.WriteAllText(capsule, "modern");
        Assert.Equal(capsule, SteamLibrary.Cover(_root, 17));
    }

    [Fact]
    public void Metadata_and_cover_lookups_never_fall_back_to_the_working_directory()
    {
        var relative = "cm-library-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(relative);
        try
        {
            var file = Install(relative, 42, "Wrong copy");
            var cache = Directory.CreateDirectory(Path.Combine(relative, "appcache", "librarycache"));
            File.WriteAllText(Path.Combine(cache.FullName, "42_" + SteamArt.CoverFile), "cover");
            File.WriteAllText(Path.Combine(relative, "steamapps", "libraryfolders.vdf"), "index");
            Assert.Null(SteamMetadata.FindName(relative, 42));
            Assert.Null(SteamMetadata.ReadLibraryIndex(relative));
            Assert.Null(SteamLibrary.Cover(relative, 42));
            Assert.False(SteamLibrary.Installed(new("steam:42", "Wrong copy", 42, file)));
        }
        finally { Directory.Delete(relative, recursive: true); }
    }

    [Fact]
    public void A_damaged_folder_or_timestamp_never_implies_a_different_game_or_negative_play_time()
    {
        File.WriteAllText(Install(_root, 4, "Misleading"), Manifest(4, "Misleading").Replace("game4", "game4 "));
        File.WriteAllText(Install(_root, 5, "Other"), Manifest(5, "Other").Replace("1725032222", "-1"));
        var item = Assert.Single(SteamLibrary.Read(_root, default));
        Assert.Equal(5, item.AppId);
        Assert.Equal(0, item.LastPlayed);
    }

    [Fact]
    public void Cancellation_is_observed_before_scanning()
    {
        Install(_root, 4, "Game");
        Assert.Throws<OperationCanceledException>(() => SteamLibrary.Read(_root, new CancellationToken(true)));
    }
}
