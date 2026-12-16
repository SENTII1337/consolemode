using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SteamMetadataTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("cm-steam-").FullName;
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Library(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(path, "steamapps"));
        return path;
    }

    private static string Manifest(string library) => Path.Combine(library, "steamapps", "appmanifest_42.acf");
    private static string Index(string library) => Path.Combine(library, "steamapps", "libraryfolders.vdf");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_bad_library_does_not_hide_the_next_one(bool invalidEncoding)
    {
        var main = Library("main");
        var bad = Library("offline");
        var other = Library("gry Łódź");
        File.WriteAllText(Index(main), string.Join("\n", new[] { main, bad, other }
            .Select(dir => $"\"path\" \"{dir.Replace("\\", "\\\\")}\"")));
        if (invalidEncoding)
            File.WriteAllBytes(Manifest(bad), [.. "\"name\" \""u8, 0xC0, 0xAF, (byte)'"']);
        else
            File.WriteAllText(Manifest(bad), "\"name\" \"bad\"" + new string(' ', SteamMetadata.MaxManifestBytes));
        File.WriteAllText(Manifest(other), "\"name\" \"Żółw 🎮\"");
        Assert.Equal("Żółw 🎮", SteamMetadata.FindName(main, 42));
        Assert.Null(SteamMetadata.FindName(main, 0));
        Assert.Null(SteamMetadata.FindName(main, 43));
    }

    [Fact]
    public void Primary_manifest_works_even_with_an_oversized_index()
    {
        var main = Library("main");
        File.WriteAllText(Index(main), new string('x', SteamMetadata.MaxIndexBytes + 1));
        Assert.Null(SteamMetadata.ReadLibraryIndex(main));
        File.WriteAllText(Manifest(main), "\"name\" \"  Test Game  \"");
        Assert.Equal("Test Game", SteamMetadata.FindName(main, 42));
    }

    [Fact]
    public void Partial_or_locked_files_do_not_block_the_menu()
    {
        var main = Library("main");
        Assert.Null(SteamMetadata.ReadLibraryIndex(main));
        File.WriteAllText(Manifest(main), "\"name\" \"unfinished");
        Assert.Null(SteamMetadata.FindName(main, 42));
        using var locked = new FileStream(Index(main), FileMode.Create, FileAccess.Write, FileShare.None);
        locked.Write("locked"u8);
        locked.Flush();
        Assert.Null(SteamMetadata.ReadLibraryIndex(main));
    }

    [Fact]
    public void Metadata_paths_must_be_absolute_and_local_before_access()
    {
        Assert.True(SteamMetadata.Local(_root));
        Assert.False(SteamMetadata.Local(null));
        Assert.False(SteamMetadata.Local(".."));
        Assert.False(SteamMetadata.Local(_root + "\0"));
        foreach (var prefix in new[] { @"\\", "//", @"\/", @"/\" })
        {
            Assert.False(SteamMetadata.Local(prefix + @"server\share\games"));
            Assert.False(SteamMetadata.Local(prefix + @"?\UNC\server\share"));
        }
    }

    [Fact]
    public void Only_short_single_line_names_reach_the_ui()
    {
        Assert.Null(SteamMetadata.DisplayName(new string('x', 513)));
        Assert.Null(SteamMetadata.DisplayName("A\r\nB"));
        Assert.Null(SteamMetadata.DisplayName(" "));
        Assert.Equal("Game", SteamMetadata.DisplayName(" Game "));
    }
}
