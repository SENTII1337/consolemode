using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class PlaynitePathTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cm-playnite-" + Guid.NewGuid().ToString("N"));

    public PlaynitePathTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(null, "playnite", true, true)]
    [InlineData(null, "consoleMenu", false, false)]
    [InlineData(null, "bigPicture", false, false)]
    [InlineData("Playnite.FullscreenApp.exe", "bigPicture", true, false)]
    [InlineData("Playnite.FullscreenApp.exe", "playnite", true, false)]
    public void A_missing_portable_launcher_stays_selected_without_becoming_a_new_default(
        string? executable, string selected, bool listed, bool needsPath)
    {
        var location = new PlayniteLocation(executable, false);
        Assert.Equal(listed, location.ShowLauncher(selected));
        Assert.Equal(needsPath, location.MissingForLaunch(selected, forLibrary: false));
        Assert.False(location.MissingForLaunch(selected, forLibrary: true));
    }

    [Fact]
    public void Portable_choice_skips_detection_and_keeps_the_resolved_executable()
    {
        var exe = Path.Combine(_dir, PlaynitePaths.FullscreenExe);
        File.WriteAllText(exe, "");

        var found = PlaynitePaths.Locate(_dir, () => throw new InvalidOperationException());

        Assert.Equal(new PlayniteLocation(exe, true), found);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("installed.exe")]
    public void Missing_portable_choice_detects_once_and_is_not_reported_as_valid(string? installed)
    {
        var calls = 0;
        var found = PlaynitePaths.Locate(_dir, () => { calls++; return installed; });

        Assert.Equal(new PlayniteLocation(installed, false), found);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Folder_resolves_to_the_fullscreen_exe_inside_it()
    {
        var exe = Path.Combine(_dir, PlaynitePaths.FullscreenExe);
        File.WriteAllText(exe, "");

        Assert.Equal(exe, PlaynitePaths.ResolveCustom(_dir));
        Assert.Equal(exe, PlaynitePaths.ResolveCustom($"\"{_dir}\""));
    }

    [Fact]
    public void Desktop_exe_is_swapped_for_its_fullscreen_sibling()
    {
        var desktop = Path.Combine(_dir, "Playnite.DesktopApp.exe");
        var fullscreen = Path.Combine(_dir, PlaynitePaths.FullscreenExe);
        File.WriteAllText(desktop, "");
        File.WriteAllText(fullscreen, "");

        Assert.Equal(fullscreen, PlaynitePaths.ResolveCustom(desktop));
    }

    [Fact]
    public void Missing_or_empty_paths_resolve_to_null()
    {
        Assert.Null(PlaynitePaths.ResolveCustom(""));
        Assert.Null(PlaynitePaths.ResolveCustom(null));
        Assert.Null(PlaynitePaths.ResolveCustom(_dir));
        Assert.Null(PlaynitePaths.ResolveCustom(Path.Combine(_dir, "notes.txt")));
    }
}
