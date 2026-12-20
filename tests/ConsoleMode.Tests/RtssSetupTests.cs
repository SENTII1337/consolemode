using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class RtssSetupTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public void Menu_checks_the_helper_once_only_for_an_installed_session(bool preview, bool installed, bool cli)
    {
        int fileReads = 0, verifications = 0;
        var options = SessionFpsOptions.Read(preview,
            () => { fileReads++; return installed; },
            () => { verifications++; return cli; });
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(!preview && installed, options.Overlay);
            Assert.Equal(!preview && installed && cli, options.Limit);
        }
        Assert.Equal(preview ? 0 : 1, fileReads);
        Assert.Equal(!preview && installed ? 1 : 0, verifications);
    }

    [Fact]
    public void Each_read_tracks_disappearing_and_replaced_files()
    {
        bool installed = true, verified = true;
        SessionFpsOptions Read() => SessionFpsOptions.Read(false, () => installed, () => verified);
        Assert.True(Read().Limit);
        verified = false;
        var withoutHelper = Read();
        Assert.True(withoutHelper.Overlay);
        Assert.False(withoutHelper.Limit);
        installed = false;
        Assert.Equal(default, Read());
        installed = verified = true;
        Assert.True(Read().Limit);
    }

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

    [Fact]
    public async Task Slow_installation_releases_settings_and_never_starts_a_second_installer()
    {
        var installer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failures = new List<Exception>();
        var attempt = new RtssInstallAttempt(failures.Add);
        var starts = 0;
        Task Start() { starts++; return installer.Task; }
        Assert.False(attempt.Pending);
        await attempt.StartAsync(Start, TimeSpan.Zero).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(installer.Task.IsCompleted);
        for (int i = 0; i < 10; i++)
        {
            Assert.True(attempt.Pending);
            Assert.False(attempt.TryFinish());
            await attempt.StartAsync(Start, TimeSpan.Zero);
        }
        Assert.Equal(1, starts);
        installer.SetResult();
        await WaitForCompletionAsync(attempt);
        Assert.False(attempt.Pending);
        Assert.False(attempt.TryFinish());
        await attempt.StartAsync(Start, TimeSpan.FromSeconds(1));
        Assert.True(attempt.TryFinish());
        Assert.Equal(2, starts);
        Assert.Empty(failures);
    }

    [Fact]
    public async Task Late_failure_is_observed_and_can_trigger_only_one_fallback_check()
    {
        var installer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failures = new List<Exception>();
        var attempt = new RtssInstallAttempt(failures.Add);
        await attempt.StartAsync(() => installer.Task, TimeSpan.Zero);
        Assert.False(attempt.TryFinish());
        var error = new IOException();
        installer.SetException(error);
        await WaitForCompletionAsync(attempt);
        Assert.Same(error, Assert.Single(failures));
        Assert.False(attempt.TryFinish());
    }

    [Fact]
    public async Task WinGet_start_failure_or_its_own_timeout_allows_an_immediate_check()
    {
        var failures = new List<Exception>();
        var attempt = new RtssInstallAttempt(failures.Add);
        await attempt.StartAsync(() => throw new InvalidOperationException(), TimeSpan.FromMinutes(5));
        Assert.True(attempt.TryFinish());
        await attempt.StartAsync(() => Task.FromException(new TimeoutException()), TimeSpan.FromMinutes(5));
        Assert.True(attempt.TryFinish());
        Assert.Collection(failures, e => Assert.IsType<InvalidOperationException>(e), e => Assert.IsType<TimeoutException>(e));
    }

    private static async Task WaitForCompletionAsync(RtssInstallAttempt attempt)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!attempt.TryFinish()) await Task.Delay(1, limit.Token);
    }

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
