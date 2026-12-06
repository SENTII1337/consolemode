using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class UpdateChannelTests
{
    [Theory]
    [InlineData(false, false, false)] // stable, not opted in: stable releases only
    [InlineData(false, true, true)]   // stable, opted in: test versions too
    [InlineData(true, false, true)]   // already on a test version: keeps getting them
    [InlineData(true, true, true)]
    public void Test_versions_are_offered_when_opted_in_or_already_installed(bool currentIsPrerelease, bool optedIn, bool expected) =>
        Assert.Equal(expected, UpdateChannel.IncludePrereleases(currentIsPrerelease, optedIn));

    [Theory]
    [InlineData("", true)]        // stable
    [InlineData(null, true)]
    [InlineData("beta", true)]    // 1.7.1-beta.2
    [InlineData("Beta", true)]
    [InlineData("rc", true)]      // 1.8.0-rc.1
    [InlineData("alpha", false)]  // 2.0.0-alpha.1: a closed test, never offered
    [InlineData("Alpha", false)]
    [InlineData("dev", false)]
    public void Only_betas_and_release_candidates_reach_the_test_channel(string? label, bool offered) =>
        Assert.Equal(offered, UpdateChannel.IsOfferedLabel(label));

    [Theory]
    [InlineData("samsung", "samsung", true)]
    [InlineData("Samsung", "SAMSUNG", true)]
    [InlineData("samsung", "", false)]
    [InlineData("samsung", "beta", false)]
    [InlineData("samsung", "rc", false)]
    [InlineData("samsung-dev", "samsung", false)]
    [InlineData("beta", "samsung", false)]
    [InlineData("rc", "samsung", false)]
    [InlineData("alpha", "samsung", false)]
    [InlineData("dev", "samsung", false)]
    public void Samsung_prereleases_are_isolated_from_the_upstream_test_channels(string candidate, string current, bool offered) =>
        Assert.Equal(offered, UpdateChannel.IsOfferedLabel(candidate, current));

    [Theory]
    [InlineData("", "samsung")]
    [InlineData("", "beta")]
    [InlineData("", "rc")]
    [InlineData("beta", "rc")]
    [InlineData("rc", "beta")]
    public void Stable_labels_and_existing_upstream_test_channels_remain_available(string candidate, string current) =>
        Assert.True(UpdateChannel.IsOfferedLabel(candidate, current));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_installed_Samsung_build_gets_its_next_prerelease_without_opting_into_upstream_betas(bool optedIn)
    {
        Assert.True(UpdateChannel.IncludePrereleases(currentIsPrerelease: true, optedIn));
        Assert.True(UpdateChannel.IsOfferedLabel("samsung", "samsung"));
        Assert.False(UpdateChannel.IsOfferedLabel("samsung", "beta"));
        Assert.False(UpdateChannel.IsOfferedLabel("samsung", ""));
    }
}
