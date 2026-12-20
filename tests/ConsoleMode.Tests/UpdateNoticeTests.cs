using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class UpdateNoticeTests
{
    private static UpdateInfo Release(string version, bool beta = false) =>
        new(version, "Console Mode", "", "", null, null, null, beta);

    [Theory]
    [InlineData(false, null, true)]
    [InlineData(false, "1.8.1", true)]
    [InlineData(false, "1.8.2", false)]
    [InlineData(true, "1.8.2", true)]
    public void The_status_and_the_banner_use_the_same_release_even_when_skipped(bool manual, string? skipped, bool show)
    {
        var update = Release("1.8.2");
        var notice = UpdateNotice.Result(update, manual, skipped, allowPrereleases: false);
        Assert.Same(update, notice.Release);
        Assert.Contains(update.Version, notice.StatusText("1.7.3"));
        Assert.Equal(show, notice.Open);
    }

    [Fact]
    public void A_check_with_no_newer_release_does_not_keep_an_install_action()
    {
        var notice = UpdateNotice.Result(null, true, null, false);
        Assert.Equal(LocalizationService.Get("LatestVersionStatus", "1.7.3"), notice.StatusText("1.7.3"));
        Assert.False(notice.Open);
        Assert.Null(notice.Release);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Apply_the_channel_at_completion_even_if_the_check_started_before_an_opt_out(bool installedBeta, bool optedIn)
    {
        var allowed = UpdateChannel.IncludePrereleases(installedBeta, optedIn);
        var beta = Release("1.8.0-beta.2", beta: true);
        var notice = UpdateNotice.Result(beta, true, null, allowed);
        Assert.Equal(allowed, notice.Open);
        Assert.Equal(allowed, notice.Release is not null);
        if (!allowed) Assert.Equal("1.7.3", notice.StatusText("1.7.3"));
    }
}
