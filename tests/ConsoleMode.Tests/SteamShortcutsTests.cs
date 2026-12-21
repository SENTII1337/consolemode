using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SteamShortcutsTests
{
    [Fact]
    public void Galaxy_handoff_grace_expires_and_cannot_cross_accounts_or_a_different_game()
    {
        var lease = new SteamLauncherLease();
        var profile = new LauncherPointerProfile("GalaxyClient.exe", "game");
        Assert.Equal(profile, lease.Select(7, 1, profile, 0));
        Assert.Equal(profile, lease.Select(0, 1, null, 2000));
        Assert.Null(lease.Select(0, 1, null, 90_001));
        lease.Select(7, 1, profile, 100_000);
        Assert.Null(lease.Select(0, 2, null, 101_000));
        lease.Select(7, 1, profile, 100_000);
        Assert.Null(lease.Select(8, 1, null, 101_000));
        lease.Select(7, 1, profile, 100_000);
        Assert.Null(lease.Select(null, 1, null, 101_000));
    }

    private const uint AppId = 0xABCDEF12;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_late_read_cannot_reenable_the_pointer_after_disable_or_a_launcher_change(bool direct)
    {
        var state = new LauncherPointerSession();
        var old = new LauncherPointerProfile("GalaxyClient.exe", "game");
        var next = new LauncherPointerProfile("REDlauncher.exe", "next");
        state.BeginSteam(true);
        state.Refresh(() =>
        {
            if (direct) state.Direct(next);
            else state.SetEnabled(false);
            return old;
        });
        Assert.Equal(direct ? next : null, state.Profile);
        Assert.Equal(direct, state.Enabled);
    }

    [Fact]
    public void Disabled_sessions_never_read_Steam_files_and_can_be_reenabled()
    {
        var state = new LauncherPointerSession();
        state.BeginSteam(false);
        state.Refresh(() => throw new InvalidOperationException("No read expected"));
        state.SetEnabled(true);
        var profile = new LauncherPointerProfile("GalaxyClient.exe", "game");
        state.Refresh(() => profile);
        Assert.Same(profile, state.Profile);
        state.Direct(null);
        Assert.False(state.Enabled);
    }

    private static byte[] File(int entries = 1, string executable = "\"C:\\GOG\\GalaxyClient.exe\"", string directory = "\"C:\\Games\\Test\"")
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);
        void Text(string key, string value) { writer.Write((byte)1); Name(key); Name(value); }
        void Name(string text) { writer.Write(Encoding.UTF8.GetBytes(text)); writer.Write((byte)0); }
        writer.Write((byte)0); Name("shortcuts");
        for (var index = 0; index < entries; index++)
        {
            writer.Write((byte)0); Name(index.ToString());
            writer.Write((byte)2); Name("appid"); writer.Write(AppId);
            Text("appname", "Gra żółw"); Text("exe", executable);
            Text("StartDir", directory); Text("LaunchOptions", "/command=runGame /gameId=1");
            writer.Write((byte)0); Name("tags"); Text("0", "Controller"); writer.Write((byte)8);
            writer.Write((byte)8);
        }
        writer.Write((byte)8); writer.Write((byte)8);
        return buffer.ToArray();
    }

    [Fact]
    public void Read_keeps_exact_shortcut_command_and_unsigned_identifier()
    {
        var shortcut = SteamShortcuts.Find(File(), AppId)!;
        Assert.Equal(AppId, shortcut.AppId);
        Assert.Equal("\"C:\\GOG\\GalaxyClient.exe\"", shortcut.Executable);
        Assert.Equal("/command=runGame /gameId=1", shortcut.Arguments);
        Assert.Equal("\"C:\\Games\\Test\"", shortcut.Directory);
        Assert.Equal(AppId, SteamShortcuts.RunningId(unchecked((int)AppId)));
        Assert.Equal(AppId, SteamShortcuts.RunningId(AppId.ToString()));
    }

    [Fact]
    public void Unknown_ambiguous_stale_or_oversized_shortcuts_do_not_enable_a_pointer()
    {
        Assert.Null(SteamShortcuts.Find(File(), 1));
        Assert.Null(SteamShortcuts.Find(File(2), AppId));
        Assert.Null(SteamShortcuts.Find(new byte[SteamShortcuts.MaxBytes + 1], AppId));
        Assert.Null(SteamShortcuts.RunningId(-1L));
        Assert.Null(SteamShortcuts.RunningId("unknown"));
        Assert.Null(SteamShortcuts.Pointer(null));
    }

    [Fact]
    public void Every_truncated_prefix_fails_closed()
    {
        var data = File();
        for (var length = 0; length < data.Length; length++)
            Assert.Null(SteamShortcuts.Find(data[..length], AppId));
        Assert.Null(SteamShortcuts.Find([.. data, 8], AppId));
        data[0] = 5;
        Assert.Null(SteamShortcuts.Find(data, AppId));
    }

    [Theory]
    [InlineData("GalaxyClient.exe", true)]
    [InlineData("REDlauncher.exe", true)]
    [InlineData("REDprelauncher.exe", true)]
    [InlineData("Cyberpunk2077.exe", true)]
    [InlineData("witcher3.exe", true)]
    [InlineData("game.exe", false)]
    [InlineData("launcher.exe", false)]
    [InlineData("steam.exe", false)]
    public void Only_a_selected_supported_local_shortcut_enables_the_launcher_mouse(string name, bool enabled)
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-steam-pointer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, name);
            System.IO.File.WriteAllText(path, "synthetic executable; never launched");
            var profile = SteamShortcuts.Pointer(new(AppId, '"' + path + '"', "", "."));
            Assert.Equal(enabled, profile is not null);
            if (profile is not null)
            {
                Assert.Equal(path, profile.Executable);
                Assert.Equal(Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(profile.Directory));
                Assert.False(LauncherPointerPolicy.IsOwnedImage(Path.Combine(root, "game.exe"), profile.Executable, profile.Directory));
            }
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Network_shortcuts_are_rejected_without_accessing_the_network()
    {
        Assert.Null(SteamShortcuts.Pointer(new(AppId, @"\\invalid\share\GalaxyClient.exe", "", "")));
    }

    [Fact]
    public void Lookup_reuses_a_parsed_shortcut_until_the_snapshot_or_identifier_changes()
    {
        var lookup = new SteamShortcutLookup();
        var bytes = File();
        var first = lookup.Find(bytes, AppId);
        Assert.NotNull(first);
        Assert.Same(first, lookup.Find(bytes, AppId));
        Assert.Null(lookup.Find(bytes, 1234));
        Assert.NotNull(lookup.Find(bytes, AppId));
        Assert.NotSame(first, lookup.Find(bytes.ToArray(), AppId));
        var previous = lookup.Find(bytes, AppId);
        lookup.Reset();
        Assert.NotSame(previous, lookup.Find(bytes, AppId));
        Assert.Null(lookup.Find(null, AppId));
        Assert.Null(lookup.Find(bytes[..^1], AppId));
        Assert.NotNull(lookup.Find(bytes, AppId));
    }

    [Fact]
    public void Repeated_missing_shortcut_lookups_do_not_reparse_or_allocate()
    {
        var lookup = new SteamShortcutLookup();
        var bytes = File();
        for (var i = 0; i < 1000; i++) lookup.Find(bytes, 1234);
        var found = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) if (lookup.Find(bytes, 1234) is not null) found++;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, found);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void A_cached_shortcut_still_resolves_an_executable_that_appears_later()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ConsoleMode-pointer-retry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var executable = Path.Combine(directory, "GalaxyClient.exe");
            var bytes = File(executable: executable, directory: directory);
            var lookup = new SteamShortcutLookup();
            var shortcut = lookup.Find(bytes, AppId);
            Assert.NotNull(shortcut);
            Assert.Null(SteamShortcuts.Pointer(shortcut));
            System.IO.File.WriteAllText(executable, "synthetic executable; never launched");
            Assert.Same(shortcut, lookup.Find(bytes, AppId));
            Assert.NotNull(SteamShortcuts.Pointer(lookup.Find(bytes, AppId)));
        }
        finally { Directory.Delete(directory, true); }
    }
}
