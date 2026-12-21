using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LaunchRecipeTests
{
    [Fact]
    public void Arguments_and_working_directory_are_kept_without_invoking_a_shell_command()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ConsoleMode-recipe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var exe = Path.Combine(folder, "game.exe");
            File.WriteAllText(exe, "");
            var recipe = LaunchRecipe.Create(exe, "--profile \"TV & sofa\"", folder);
            var info = recipe.StartInfo();
            Directory.CreateDirectory(Path.Combine(folder, "mods"));
            Assert.Equal(Path.Combine(folder, "mods"), LaunchRecipe.Create(exe, "", "mods").WorkingDirectory);
            Assert.Equal(exe, info.FileName);
            Assert.Equal("--profile \"TV & sofa\"", info.Arguments);
            Assert.Equal(folder, info.WorkingDirectory);
            Assert.Throws<InvalidDataException>(() => LaunchRecipe.Create(exe, "bad\0args", folder));
            Assert.Throws<InvalidDataException>(() => LaunchRecipe.Create(exe, "", Path.Combine(folder, "missing")));
            var script = Path.Combine(folder, "game.cmd");
            File.WriteAllText(script, "");
            Assert.Throws<InvalidDataException>(() => LaunchRecipe.Create(script, "", folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Native_shortcut_import_reads_the_saved_command_without_running_the_target()
    {
        if (!OperatingSystem.IsWindows()) return;
        var folder = Path.Combine(Path.GetTempPath(), "ConsoleMode-link-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        object? shortcut = null;
        try
        {
            var exe = Path.Combine(folder, "not-a-runnable-game.exe");
            File.WriteAllText(exe, "This target must never be executed.");
            var link = Path.Combine(folder, "Example.lnk");
            dynamic writer = shell;
            shortcut = writer.CreateShortcut(link);
            dynamic data = shortcut;
            data.TargetPath = exe;
            data.Arguments = "--profile \"TV sofa\" /gameId=123";
            data.WorkingDirectory = folder;
            data.Save();
            var recipe = LaunchShortcut.Read(link);
            Assert.Equal(exe, recipe.Executable, ignoreCase: true);
            Assert.Equal("--profile \"TV sofa\" /gameId=123", recipe.Arguments);
            Assert.Equal(folder, recipe.WorkingDirectory, ignoreCase: true);
            Assert.Equal("This target must never be executed.", File.ReadAllText(exe));
        }
        finally
        {
            if (shortcut is not null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData(@"C:\Games\Cyberpunk\REDprelauncher.exe", @"C:\GOG\GalaxyClient.exe", @"C:\Games\Cyberpunk", true)]
    [InlineData(@"C:\Games\Other\REDprelauncher.exe", @"C:\GOG\GalaxyClient.exe", @"C:\Games\Cyberpunk", false)]
    [InlineData(@"C:\Games\Cyberpunk\bin\x64\Cyberpunk2077.exe", @"C:\GOG\GalaxyClient.exe", @"C:\Games\Cyberpunk", false)]
    [InlineData(@"C:\GOG\GalaxyClient.exe", @"C:\GOG\GalaxyClient.exe", @"C:\Games\Cyberpunk", true)]
    [InlineData(@"C:\Other\GalaxyClient.exe", @"C:\GOG\GalaxyClient.exe", @"C:\Games\Cyberpunk", false)]
    public void Automatic_pointer_is_limited_to_the_selected_launcher(string image, string launcher, string directory, bool expected) =>
        Assert.Equal(expected, LauncherPointerPolicy.IsOwnedImage(image, launcher, directory));

    [Theory]
    [InlineData("GalaxyClient.exe", true)]
    [InlineData("Cyberpunk2077.exe", true)]
    [InlineData("witcher3.exe", true)]
    [InlineData("REDprelauncher.exe", true)]
    [InlineData("unrelated.exe", false)]
    [InlineData("launcher.exe", false)]
    public void Shared_REDlauncher_matches_only_the_known_installation_for_a_supported_game(string selected, bool expected)
    {
        const string shared = @"C:\Users\Lab\AppData\Local\Programs\CD Projekt Red\REDlauncher\REDlauncher.exe";
        var executable = @"C:\Games\Example\" + selected;
        Assert.Equal(expected, LauncherPointerPolicy.IsOwnedImage(shared, executable, @"C:\Games\Example", shared));
        Assert.False(LauncherPointerPolicy.IsOwnedImage(@"C:\Other\REDlauncher.exe", executable, @"C:\Games\Example", shared));
        Assert.False(LauncherPointerPolicy.IsOwnedImage(shared + ".exe", executable, @"C:\Games\Example", shared));
        Assert.False(LauncherPointerPolicy.IsOwnedImage(shared, executable, @"C:\Games\Example"));
        Assert.False(LauncherPointerPolicy.IsOwnedImage(@"C:\Games\Example\bin\x64\Cyberpunk2077.exe", executable, @"C:\Games\Example", shared));
    }

    [Fact]
    public void Galaxy_handoff_uses_installed_game_images_and_does_not_change_the_launch_command()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ConsoleMode-gog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "bin", "x64"));
        try
        {
            var exe = Path.Combine(folder, "bin", "x64", "Cyberpunk2077.exe");
            File.WriteAllText(exe, "");
            File.WriteAllText(Path.Combine(folder, "REDprelauncher.exe"), "");
            var metadata = Path.Combine(folder, "goggame-123.info");
            var manifest = "{\"playTasks\":[{\"isPrimary\":true,\"path\":\"REDprelauncher.exe\"}]}";
            File.WriteAllText(metadata, manifest);
            Assert.Equal(exe, Assert.Single(GogLaunchMetadata.Discover("GalaxyClient.exe", "/gameId=123", folder)));
            Assert.Equal(manifest, File.ReadAllText(metadata));
            File.WriteAllText(metadata, "[]");
            Assert.Equal(exe, Assert.Single(GogLaunchMetadata.Discover("GalaxyClient.exe", "", folder)));
            File.Delete(exe);
            Assert.Empty(GogLaunchMetadata.Discover("GalaxyClient.exe", "", folder));
            File.WriteAllText(metadata, "{ broken");
            Assert.Empty(GogLaunchMetadata.Discover("GalaxyClient.exe", "", folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Pointer_source_loss_cancels_a_click_instead_of_pressing_a_different_window()
    {
        var gesture = new ClickGesture();
        gesture.Update(false, TimeSpan.Zero);
        gesture.Update(true, TimeSpan.FromMilliseconds(10));
        Assert.False(gesture.Reset());
        Assert.Equal(ClickEvent.None, gesture.Update(false, TimeSpan.FromMilliseconds(80)));
    }

    [Fact]
    public void Two_games_using_Galaxy_have_separate_history_identifiers()
    {
        var first = new ConsoleMode.Models.CustomAppEntry { Id = "1", Name = "First", Path = @"C:\GOG\GalaxyClient.exe", Arguments = "/gameId=1" };
        var second = new ConsoleMode.Models.CustomAppEntry { Id = "2", Name = "Second", Path = first.Path, Arguments = "/gameId=2" };
        var game1 = LibraryGame.Custom(first, "First")!;
        var game2 = LibraryGame.Custom(second, "Second")!;
        Assert.NotEqual(game1.HistoryKey, game2.HistoryKey);
        Assert.Equal(game1.HistoryKey, LibraryGame.Custom(first, "Renamed")!.HistoryKey);
    }

    [Fact]
    public void The_first_intentional_click_after_neutral_input_is_preserved()
    {
        var owner = new ControllerPointerOwner();
        var gesture = new ControllerPointerGesture();
        ControllerPointerSample pad = new("sony", 0, 0, 0, 0, false);
        gesture.Update(owner.Select([pad]), TimeSpan.Zero);
        Assert.Equal(ClickEvent.None, gesture.Update(owner.Select([pad with { A = true }]), TimeSpan.FromMilliseconds(10)));
        Assert.Equal(ClickEvent.None, gesture.Update(owner.Select([pad]), TimeSpan.FromMilliseconds(50)));
        Assert.Equal(ClickEvent.LeftClick, gesture.Update(owner.Select([pad]), TimeSpan.FromMilliseconds(400)));
    }

    [Fact]
    public void Disconnect_during_a_pending_tap_cancels_the_click()
    {
        var owner = new ControllerPointerOwner();
        var gesture = new ControllerPointerGesture();
        ControllerPointerSample pad = new("sony", 0, 0, 0, 0, false);
        gesture.Update(owner.Select([pad]), TimeSpan.Zero);
        gesture.Update(owner.Select([pad with { A = true }]), TimeSpan.FromMilliseconds(10));
        gesture.Update(owner.Select([pad]), TimeSpan.FromMilliseconds(50));
        Assert.Equal(ClickEvent.None, gesture.Update(owner.Select([]), TimeSpan.FromMilliseconds(100)));
        Assert.Equal(ClickEvent.None, gesture.Update(owner.Select([pad]), TimeSpan.FromMilliseconds(400)));
    }

    [Fact]
    public void Diagonal_motion_activates_the_same_radial_dead_zone_as_the_pointer()
    {
        var owner = new ControllerPointerOwner();
        ControllerPointerSample pad = new("sony", 0, 0, 0, 0, false);
        owner.Select([pad]);
        var diagonal = pad with { LeftX = 0.15, LeftY = 0.15 };
        Assert.NotEqual((0, 0), new PointerMotion().Step(diagonal.LeftX, diagonal.LeftY, 1, 1080));
        Assert.Equal(diagonal, owner.Select([diagonal]));
    }

    [Theory]
    [InlineData(0.25, 0)]
    [InlineData(0, 0.25)]
    [InlineData(0.25, 0.25)]
    public void Right_stick_noise_below_the_scroll_dead_zone_does_not_claim_the_mouse(double x, double y)
    {
        var owner = new ControllerPointerOwner();
        ControllerPointerSample resting = new("sony", 0, 0, 0, 0, false);
        owner.Select([resting]);
        var drift = resting with { RightX = x, RightY = y };
        Assert.Equal(0, new WheelMotion().Step(drift.RightX, 1));
        Assert.Equal(0, new WheelMotion().Step(drift.RightY, 1));
        Assert.Null(owner.Select([drift]).Source);
    }
}
