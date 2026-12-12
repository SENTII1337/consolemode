using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GamingResourcesTests
{
    [Theory]
    [InlineData(false, 60)]
    [InlineData(true, 20)]
    public void First_hardware_sample_stays_prompt_and_only_the_following_samples_slow_down(bool enabled, int expected)
    {
        var policy = new GamingResources(enabled);
        Assert.Equal(1000, GamingResources.FirstSampleMs);
        Assert.InRange(policy.HardwareIntervalMs, 1000, 3000);
        var count = 0;
        for (var ms = GamingResources.FirstSampleMs; ms <= 60_000; ms += policy.HardwareIntervalMs) ++count;
        Assert.Equal(expected, count);
    }

    [Theory]
    [InlineData(false, true, false, false, 30, false)]
    [InlineData(true, false, false, false, 30, false)]
    [InlineData(true, false, false, true, 30, false)]
    [InlineData(true, true, true, false, 30, false)]
    [InlineData(true, true, false, true, 30, true)]
    [InlineData(true, true, false, false, 60, true)]
    [InlineData(true, true, true, true, 30, false)]
    public void Only_unattended_games_reduce_battery_reads_and_only_inactive_home_releases_art(
        bool enabled, bool session, bool home, bool menu, int seconds, bool release)
    {
        var activity = new ControllerActivity(home, session, menu, false);
        var policy = new GamingResources(enabled);
        Assert.Equal(TimeSpan.FromSeconds(seconds), policy.BatteryInterval(activity));
        Assert.Equal(release, policy.ReleaseHomeArt(activity));
        Assert.Equal(session || home || menu, activity.Battery);
    }
}
