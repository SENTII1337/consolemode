using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SteamLauncherProfilesTests
{
    [Theory]
    [InlineData(1091500u, "bin/x64/Cyberpunk2077.exe")]
    [InlineData(292030u, "bin/x64/witcher3.exe")]
    [InlineData(292030u, "bin/x64_dx12/witcher3.exe")]
    public void Installed_Steam_editions_in_a_secondary_library_enable_only_their_launcher(uint id, string relative)
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-steam-native-" + Guid.NewGuid().ToString("N"));
        var library = Path.Combine(root, "secondary");
        var folder = Path.Combine(library, "steamapps", "common", "TestGame");
        var image = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.Combine(root, "steamapps"));
        Directory.CreateDirectory(Path.GetDirectoryName(image)!);
        try
        {
            File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\" { \"1\" { \"path\" \"" + library.Replace("\\", "\\\\") + "\" } }");
            var manifest = Path.Combine(library, "steamapps", $"appmanifest_{id}.acf");
            string Metadata(uint gameId, string state = "4", string install = "TestGame") =>
                $"\"AppState\" {{ \"appid\" \"{gameId}\" \"name\" \"Test\" \"StateFlags\" \"{state}\" \"installdir\" \"{install}\" }}";
            File.WriteAllText(manifest, Metadata(id));
            Assert.Null(SteamLauncherProfiles.ReadNative(root, id)); // Metadata alone is not an installed image.
            File.WriteAllText(image, "synthetic game; never launched");
            var profile = SteamLauncherProfiles.ReadNative(root, id);
            Assert.NotNull(profile);
            Assert.Equal(image, profile.Executable);
            Assert.Equal(folder, profile.Directory);
            Assert.True(LauncherPointerPolicy.IsOwnedImage(Path.Combine(folder, "REDprelauncher.exe"), profile.Executable, folder));
            Assert.False(LauncherPointerPolicy.IsOwnedImage(image, profile.Executable, folder));
            File.WriteAllText(manifest, Metadata(id, "5"));
            Assert.Null(SteamLauncherProfiles.ReadNative(root, id)); // Incomplete/update state.
            File.WriteAllText(manifest, Metadata(123));
            Assert.Null(SteamLauncherProfiles.ReadNative(root, id));
            File.WriteAllText(manifest, Metadata(id, install: "../Other"));
            Assert.Null(SteamLauncherProfiles.ReadNative(root, id));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Other_games_and_network_roots_do_not_enable_a_native_launcher_profile()
    {
        Assert.False(SteamLauncherProfiles.Supported(123));
        Assert.Null(SteamLauncherProfiles.ReadNative(Path.GetTempPath(), 123));
        Assert.Null(SteamLauncherProfiles.ReadNative(@"\\invalid\share", 1091500));
        Assert.Null(SteamLauncherProfiles.ReadNative(null, 292030));
    }
}
