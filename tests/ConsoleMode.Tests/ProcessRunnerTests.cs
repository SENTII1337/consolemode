using System.Diagnostics;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ProcessRunnerTests
{
    // Use only local, non-interactive helpers. No RTSS, adapters or user settings are touched.
    private static string Shell => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe")
        : "/bin/sh";

    private static string[] Script(string windows, string unix) => OperatingSystem.IsWindows()
        ? ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", windows]
        : ["-c", unix];

    private static string[] Slow => Script("Start-Sleep -Seconds 30", "sleep 30");

    [Fact]
    public async Task Silent_setup_runner_reports_real_exit_code_without_installing_anything()
    {
        var code = await ProcessRunner.RunSetupAsync(Shell, Script("exit 7", "exit 7"), TimeSpan.FromSeconds(10), default);
        Assert.Equal(7, code);
    }

    [Fact]
    public async Task Silent_setup_deadline_is_bounded_and_distinct_from_cancellation()
    {
        var running = ProcessRunner.RunSetupAsync(Shell, Slow, TimeSpan.FromMilliseconds(300), default);
        Assert.Same(running, await Task.WhenAny(running, Task.Delay(TimeSpan.FromSeconds(12))));
        await Assert.ThrowsAsync<TimeoutException>(() => running);
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ProcessRunner.RunSetupAsync(
            "should-not-start", [], TimeSpan.FromMinutes(5), stop.Token));
    }

    [Fact]
    public async Task Both_pipes_are_drained_even_when_stderr_fills_first()
    {
        var args = Script("[Console]::Error.Write('x' * 300000); [Console]::Write(' 123 ')",
            "printf '%0300000d' 0 >&2; printf ' 123 '");
        Assert.Equal("123", await ProcessRunner.RunCaptureAsync(Shell, args));
    }

    [Fact]
    public void Exit_code_only_does_not_block_on_output()
    {
        var args = Script("[Console]::Write('x' * 300000); [Console]::Error.Write('y' * 300000); exit 7",
            "printf '%0300000d' 0; printf '%0300000d' 0 >&2; exit 7");
        Assert.Equal(7, ProcessRunner.Run(Shell, args, 8000));
    }

    [Fact]
    public void A_hung_helper_does_not_block_waiting_for_eof()
    {
        var timer = Stopwatch.StartNew();
        var error = Assert.Throws<TimeoutException>(() => ProcessRunner.RunCapture(Shell, Slow, 300));
        Assert.Contains("300 ms", error.Message);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(15), timer.Elapsed.ToString());
    }

    [Fact]
    public async Task Cancellation_is_distinct_from_a_timeout()
    {
        using var cts = new CancellationTokenSource();
        var result = ProcessRunner.RunCaptureAsync(Shell, Slow, 8000, cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ProcessRunner.RunCaptureAsync("must-never-start", [], token: cts.Token));
    }

    [Fact]
    public void Failures_do_not_copy_commands_into_the_message_and_limit_diagnostic_text()
    {
        var args = Script("$secret='private-argument'; [Console]::Error.Write('problem' + ('x' * 10000)); exit 3",
            "secret='private-argument'; printf 'problem%010000d' 0 >&2; exit 3");
        var error = Assert.Throws<InvalidOperationException>(() => ProcessRunner.RunCapture(Shell, args));
        Assert.Contains("problem", error.Message);
        Assert.DoesNotContain("private-argument", error.Message);
        Assert.True(error.Message.Length < 5000);
    }

    [Fact]
    public void Excessive_output_is_not_returned_as_a_truncated_result()
    {
        var args = Script("[Console]::Write('x' * 300000)", "printf '%0300000d' 0");
        Assert.Throws<InvalidDataException>(() => ProcessRunner.RunCapture(Shell, args));
    }

    [Fact]
    public void An_explicit_ok_still_counts_for_the_rtss_helper()
    {
        var args = Script("[Console]::WriteLine('OK'); exit 1", "printf 'OK\\n'; exit 1");
        Assert.Equal("OK", ProcessRunner.RunCapture(Shell, args));
    }
}
