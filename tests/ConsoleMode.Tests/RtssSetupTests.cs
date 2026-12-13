using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class RtssSetupTests
{
    [Theory]
    [InlineData(false, false, false, "RtssAbsent", "FpsUnavailable")]
    [InlineData(false, false, true, "RtssAbsent", "FpsUnavailable")]
    [InlineData(true, false, true, "RtssInstalled", "FpsAvailable")]
    [InlineData(true, true, false, "RtssRunning", "RtssNoCli")]
    [InlineData(true, true, true, "RtssRunning", "FpsAvailable")]
    public void SeparatesCounterAndLimiter(bool installed, bool running, bool cli, string state, string help)
    {
        var result = new RtssStatus(installed ? "RTSS.exe" : null, null, running, cli);
        Assert.Equal(installed, result.Installed);
        Assert.Equal(installed && cli, result.Ready);
        Assert.Equal(state, result.StatusKey);
        Assert.Equal(help, result.HelpKey);
    }

    [Fact]
    public void ResolvesFirstValidLocalPathWithoutRepeatingProbes()
    {
        var missing = Path.GetFullPath("old/RTSS.exe");
        var custom = Path.GetFullPath("My tools/RTSS.exe");
        var seen = new List<string>();
        var result = RtssSetup.Locate([null, "RTSS.exe", @"\\host\share\RTSS.exe", Path.GetFullPath("other.exe"),
            missing, missing.ToUpperInvariant(), '"' + custom + '"', Path.GetFullPath("RTSS.exe")],
            file => { seen.Add(file); return file == custom; });
        Assert.Equal(custom, result);
        Assert.Equal(new[] { missing, custom }, seen);
    }

    [Fact]
    public void InaccessiblePathDoesNotStopDiscovery()
    {
        var path = Path.GetFullPath("RTSS.exe");
        Assert.Equal(path, RtssSetup.Locate([Path.GetFullPath("bad/RTSS.exe"), path],
            candidate => candidate == path ? true : throw new UnauthorizedAccessException()));
    }

    [Fact]
    public async Task ExistingInstallationSkipsWinGet() =>
        Assert.True(await RtssSetup.InstallAsync(() => true, () => throw new InvalidOperationException()));

    [Theory]
    [InlineData(-1, false)]
    [InlineData(1602, false)]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task InstallationAlwaysRequiresDetection(int exitCode, bool detected)
    {
        var calls = 0;
        var success = await RtssSetup.InstallAsync(() => calls > 0 && detected,
            () => { calls++; return Task.FromResult(exitCode); });
        Assert.Equal(detected, success);
        Assert.Equal(1, calls);
    }
}
