using System.Diagnostics;
using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class CustomProcessWatchTests
{
    private sealed class Instance(int id = 42, long created = 200, string image = @"C:\Games\Demo.exe") : IWatchedProcess
    {
        public int Id => id;
        public long Created => created;
        public string Image => image;
        public bool IsRunning { get; set; } = true;
        public int Disposals { get; private set; }
        public void Dispose() => Disposals++;
    }

    [Fact]
    public void Healthy_process_uses_one_lookup_then_disposes_at_the_end()
    {
        var finds = 0;
        var opens = 0;
        var instance = new Instance();
        using (var watch = new CustomProcessWatch(100, _ => { finds++; return [11, 42]; },
                   id => { Assert.Equal(42, id); opens++; return instance; }, () => throw new Exception()))
        {
            for (var i = 0; i < 10_000; i++) Assert.True(watch.Observe("Demo", 42));
            Assert.Equal(1, finds);
            Assert.Equal(1, opens);
            Assert.Equal(0, instance.Disposals);
        }
        Assert.Equal(1, instance.Disposals);
    }

    [Fact]
    public void Restart_disposes_the_old_instance_and_checks_the_new_one()
    {
        var first = new Instance();
        var second = new Instance(43, 201);
        var active = first;
        using var watch = new CustomProcessWatch(100, _ => [active.Id], _ => active, () => []);
        Assert.True(watch.Observe("DEMO", null));
        first.IsRunning = false;
        active = second;
        Assert.True(watch.Observe("Demo", null));
        Assert.Same(second, watch.Current);
        Assert.Equal(1, first.Disposals);
    }

    [Fact]
    public void Only_the_exact_original_program_can_receive_a_single_instance_launch()
    {
        using var same = new CustomProcessWatch(300, _ => [42], _ => new Instance(), () => [], @"c:\GAMES\demo.EXE");
        using var other = new CustomProcessWatch(300, _ => [42], _ => new Instance(), () => [], @"D:\Demo.exe");
        Assert.True(same.Observe("Demo", 77));
        Assert.False(other.Observe("Demo", 77));
        Assert.Null(other.Current);
    }

    [Fact]
    public void Direct_library_launch_can_track_only_the_exact_launch_image()
    {
        using var same = new CustomProcessWatch(100, _ => [42], _ => new Instance(), () => [], @"c:\GAMES\demo.EXE");
        using var other = new CustomProcessWatch(100, _ => [42], _ => new Instance(), () => [], @"D:\Demo.exe");
        Assert.True(same.Observe("Demo", null));
        Assert.True(other.Observe("Demo", null));
        Assert.NotNull(same.Profile(false, fromLibrary: true));
        Assert.Null(same.Profile(false));
        Assert.Null(other.Profile(false, fromLibrary: true));
    }

    [Fact]
    public void Only_an_explicitly_named_and_verified_live_process_can_provide_a_profile()
    {
        var process = new Instance();
        using var watch = new CustomProcessWatch(100, _ => [42], _ => process, () => []);
        Assert.Null(watch.Profile(true));
        Assert.True(watch.Observe("Demo", null));
        Assert.Null(watch.Profile(false));
        var key = watch.Profile(true);
        Assert.Equal(GameKey.Program(process.Image), key);
        Assert.Same(key, watch.Profile(true));
        process.IsRunning = false;
        Assert.Null(watch.Profile(true));
    }

    [Fact]
    public void Headless_app_checks_for_a_late_window_less_often_until_one_arrives()
    {
        using var watch = new CustomProcessWatch(100, _ => [42], _ => new Instance(), () => []);
        Assert.False(watch.ShouldFindWindow(0));
        Assert.True(watch.Observe("Demo", 42));
        for (var i = 0; i < 8; i++) Assert.True(watch.ShouldFindWindow(i * 2000));
        Assert.False(watch.ShouldFindWindow(28_999));
        Assert.True(watch.ShouldFindWindow(29_000));
        watch.WindowFound();
        Assert.True(watch.ShouldFindWindow(30_000));
    }

    [Fact]
    public void A_same_name_replacement_from_a_different_folder_cannot_take_over()
    {
        var active = new Instance();
        using var watch = new CustomProcessWatch(100, _ => [active.Id], _ => active, () => []);
        Assert.True(watch.Observe("Demo", null));
        active.IsRunning = false;
        active = new Instance(43, 300, @"D:\Another\Demo.exe");
        Assert.False(watch.Observe("Demo", null));
        Assert.Null(watch.Current);
        Assert.Equal(1, active.Disposals);
    }

    [Fact]
    public void Protected_and_ambiguous_names_can_keep_the_session_without_owning_a_window()
    {
        var opens = 0;
        int[] ids = [42, 43];
        using var watch = new CustomProcessWatch(100, _ => ids, _ => { opens++; return null; }, () => []);
        Assert.True(watch.Observe("Demo", null));
        Assert.Equal(0, opens);
        ids = [42];
        Assert.True(watch.Observe("Demo", null));
        Assert.Equal(1, opens);
        Assert.Null(watch.Current);
        ids = [];
        Assert.False(watch.Observe("Demo", null));
    }

    [Fact]
    public void Window_placement_requires_the_process_id_creation_time_and_a_live_instance()
    {
        var instance = new Instance();
        using var watch = new CustomProcessWatch(100, _ => [42], _ => instance, () => []);
        var window = new SwitchWindow(10, "Game", "Demo", null, 42, 9, 200, "DemoClass");
        Assert.False(watch.Owns(window));
        Assert.True(watch.Observe("Demo", null));
        Assert.True(watch.Owns(window));
        Assert.False(watch.Owns(window with { ProcessId = 50 }));
        Assert.False(watch.Owns(window with { Created = 201 }));
        instance.IsRunning = false;
        Assert.False(watch.Owns(window));
    }

    [Fact]
    public void Missing_child_does_not_scan_the_process_tree_forever()
    {
        var scans = 0;
        using var watch = new CustomProcessWatch(100, _ => [], _ => null, () => { scans++; return []; });
        for (long i = 0; i < 3_600_000; i += 1500) Assert.Null(watch.Follow(8, "Loader", i));
        Assert.Equal(6, scans);
    }

    [Fact]
    public void Hand_off_can_follow_a_delayed_child_through_a_console_helper()
    {
        var scans = 0;
        var instance = new Instance();
        using var watch = new CustomProcessWatch(100, _ => throw new Exception(), _ => instance,
            () => ++scans == 1 ? [] : [(13, 8, "cmd.exe"), (42, 13, "Demo.exe")]);
        Assert.Null(watch.Follow(8, "Loader", 0));
        Assert.Null(watch.Follow(8, "Loader", 1000));
        Assert.Equal("Demo", watch.Follow(8, "Loader", 2000));
        Assert.True(watch.Observe("Demo", null));
        Assert.Equal(2, scans);
        Assert.Same(instance, watch.Current);
    }

    [Fact]
    public void Do_not_guess_between_siblings_or_follow_a_reused_parent_pid()
    {
        Assert.Null(CustomApp.HandOffTarget([(8, 1, "Other.exe"), (42, 8, "Demo.exe")], 8));
        Assert.Null(CustomApp.HandOffTarget([(42, 8, "Demo.exe"), (43, 8, "Another.exe")], 8));
        Assert.Null(CustomApp.HandOffTarget([(42, 8, "Demo.exe"), (43, 8, "Demo.exe")], 8));
    }

    [Theory]
    [InlineData(42, 99, "Demo.exe")]
    [InlineData(42, 201, "Other.exe")]
    [InlineData(41, 200, "Demo.exe")]
    public void Reject_a_child_older_than_the_launcher_or_replaced_after_the_snapshot(int pid, long created, string name)
    {
        var instance = new Instance(pid, created, name);
        using var watch = new CustomProcessWatch(100, _ => [], _ => instance, () => [(42, 8, "Demo.exe")]);
        Assert.Null(watch.Follow(8, "Loader", 0));
        Assert.Null(watch.Current);
        Assert.Equal(1, instance.Disposals);
    }

    [Fact]
    public async Task Windows_handle_tracks_one_isolated_helper_until_exit()
    {
        if (!OperatingSystem.IsWindows()) return;
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            ArgumentList = { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "[void][Console]::ReadLine()" }
        };
        using var helper = Process.Start(start)!;
        try
        {
            using var lifetime = ProcessLifetime.Open(helper.Id);
            Assert.NotNull(lifetime);
            Assert.Equal(helper.Id, lifetime.Id);
            Assert.True(lifetime.IsRunning);
            var (path, created) = ProcessLifetime.OwnerOf((uint)helper.Id);
            Assert.Equal(path, lifetime.Image);
            Assert.Equal(created, lifetime.Created);
            helper.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await helper.WaitForExitAsync(timeout.Token);
            Assert.False(lifetime.IsRunning);
            Assert.Equal(0, helper.ExitCode);
        }
        finally
        {
            helper.StandardInput.Close();
            if (!helper.HasExited) helper.Kill();
        }
    }

    [Fact]
    public void Galaxy_can_stay_open_while_the_exact_game_image_owns_the_session()
    {
        var game = new Instance(77, 300, @"C:\Games\Cyberpunk\bin\x64\Cyberpunk2077.exe");
        var galaxy = new Instance(12, 50, @"C:\GOG\GalaxyClient.exe");
        using var watch = new CustomProcessWatch(100,
            name => name == "Cyberpunk2077" ? [77] : [12],
            id => id == 77 ? game : galaxy, () => [],
            galaxy.Image, [game.Image]);
        Assert.True(watch.Observe("GalaxyClient", 12));
        Assert.Same(game, watch.Current);
        Assert.NotNull(watch.Profile(false, true));
        game.IsRunning = false;
        Assert.False(watch.Observe("GalaxyClient", 12));
        Assert.Null(watch.Current);
        Assert.True(galaxy.IsRunning);
    }

    [Fact]
    public void A_same_name_game_in_another_folder_does_not_replace_the_expected_image()
    {
        var other = new Instance(77, 300, @"D:\Other\witcher3.exe");
        using var watch = new CustomProcessWatch(100, _ => [77], _ => other, () => [],
            @"C:\GOG\GalaxyClient.exe", [@"C:\Games\Witcher\bin\x64\witcher3.exe"]);
        Assert.False(watch.Observe("GalaxyClient", 12));
        Assert.Null(watch.Current);
        Assert.Equal(1, other.Disposals);
    }
}
