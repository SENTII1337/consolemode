using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class GameLaunchOptionsTests
{
    [Fact]
    public void Inheritance_does_not_confuse_explicit_off_and_unlimited_with_null()
    {
        var key = GameKey.Steam(42);
        Assert.Null(GameLaunchOptions.Create(key, "Game", null, null, null, null, "Old audio", " "));
        var profile = GameLaunchOptions.Create(key, "Game", null, false, 0, null, "Old audio", null)!;
        Assert.False(profile.Hdr);
        Assert.Equal(0, profile.FpsLimit);
        Assert.Null(profile.Mode);
        Assert.Null(profile.AudioDeviceName);
        Assert.Equal(key, GameKey.From(profile));
        var mode = new SavedDisplayMode { Frequency = 120 };
        var program = GameKey.Program(@"C:\Games\Demo.exe");
        var other = GameLaunchOptions.Create(program, "Program", mode, null, null, "tv", "HDMI", " -f ")!;
        Assert.Equal(program, GameKey.From(other));
        Assert.Same(mode, other.Mode);
        Assert.Equal("-f", other.LaunchArguments);
        Assert.Equal("tv", other.AudioDeviceId);
        Assert.DoesNotContain("Games", JsonSerializer.Serialize(other));
    }

    [Fact]
    public void Removing_an_override_retains_the_other_fields_and_does_not_mutate_the_original()
    {
        var before = GameLaunchOptions.Create(GameKey.Steam(42), "Game", new() { Frequency = 120 },
            false, 0, "tv", "HDMI", "-f")!;
        var after = GameLaunchOptions.Inherit(before, "audio")!;
        Assert.Null(after.AudioDeviceId);
        Assert.Null(after.AudioDeviceName);
        Assert.Equal("tv", before.AudioDeviceId);
        Assert.Equal("-f", after.LaunchArguments);
        Assert.False(after.Hdr);
        Assert.Equal(0, after.FpsLimit);
        foreach (var field in new[] { "mode", "hdr", "fps" }) after = GameLaunchOptions.Inherit(after, field)!;
        Assert.Null(GameLaunchOptions.Inherit(after, "args"));
    }

    [Fact]
    public void Editing_display_settings_retains_legacy_arguments_without_putting_them_in_the_summary()
    {
        var profile = new GameProfile { SteamAppId = 42, Hdr = true, FpsLimit = 60, LaunchArguments = "-lang pl" };
        var updated = GameLaunchOptions.Inherit(profile, "hdr")!;
        Assert.Equal("-lang pl", updated.LaunchArguments);
        Assert.Null(updated.Hdr);
        Assert.Equal(60, updated.FpsLimit);
        Assert.DoesNotContain("-lang", GameProfiles.Summary(updated, "on", "off", "free", "default"));
    }

    [Fact]
    public void Old_profiles_remain_valid_invalid_arguments_never_reach_the_launcher()
    {
        var old = JsonSerializer.Deserialize<GameProfile>("""{"SteamAppId":42,"FpsLimit":60}""")!;
        Assert.Null(old.LaunchArguments);
        Assert.Equal(60, old.FpsLimit);
        Assert.Null(GameLaunchOptions.Arguments("one\ntwo"));
        Assert.Null(GameLaunchOptions.Arguments("one\0two"));
        Assert.Null(GameLaunchOptions.Arguments(new('a', 513)));
        Assert.NotNull(GameLaunchOptions.Arguments(new('a', 512)));
        old.FpsLimit = null;
        old.LaunchArguments = "-fullscreen";
        Assert.False(GameProfiles.IsEmpty(old));
    }
}
