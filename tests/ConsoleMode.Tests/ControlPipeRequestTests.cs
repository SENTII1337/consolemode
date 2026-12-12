using System.Text;
using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControlPipeRequestTests
{
    private sealed class Chunks(byte[] bytes, int limit) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) =>
            base.ReadAsync(buffer[..Math.Min(limit, buffer.Length)], token);
    }

    [Theory]
    [InlineData(1, "\n")]
    [InlineData(2, "\r\n")]
    [InlineData(8, "\r")]
    [InlineData(4096, "")]
    public async Task Split_multibyte_text_and_line_endings_preserve_commands(int chunk, string terminator)
    {
        using var stream = new Chunks(Encoding.UTF8.GetBytes("{\"from\":\"pad 🎮\",\"cmd\":\"show\"}" + terminator), chunk);
        Assert.Equal("show", await ControlProtocol.ReadCommandAsync(stream, default));
    }

    [Theory]
    [InlineData(0, "start")]
    [InlineData(1, "")]
    [InlineData(100000, "")]
    public async Task The_first_line_is_bounded_in_bytes_before_decoding(int extra, string expected)
    {
        const string prefix = "{\"cmd\":\"start\",\"text\":\"żółć\"}";
        var spaces = ControlProtocol.MaxRequestBytes - Encoding.UTF8.GetByteCount(prefix) + extra;
        using var stream = new Chunks(Encoding.UTF8.GetBytes(prefix + new string(' ', spaces) + "\r\n"), 13);
        Assert.Equal(expected, await ControlProtocol.ReadCommandAsync(stream, default));
        Assert.True(stream.Position <= ControlProtocol.MaxRequestBytes + 1);
    }

    [Fact]
    public async Task Invalid_utf8_never_becomes_a_usable_command()
    {
        using var stream = new MemoryStream([.. Encoding.UTF8.GetBytes("{\"cmd\":\"start\",\"from\":\""), 0xff, 34, 125, 10]);
        Assert.Empty(await ControlProtocol.ReadCommandAsync(stream, default));
    }

    [Fact]
    public async Task Only_the_first_line_is_used()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("{\"cmd\":\"status\"}\n{\"cmd\":\"start\"}\n"));
        Assert.Equal("status", await ControlProtocol.ReadCommandAsync(stream, default));
    }

    [Theory]
    [InlineData("""{"cmd":"show","cmd":"start"}""")]
    [InlineData("""{"c\u006dd":"stop","cmd":"status"}""")]
    [InlineData("""{"cmd":"\ud800"}""")]
    [InlineData("""{"cmd":"start","extra":[[[[[[[[[[[[[[[[[]]]]]]]]]]]]]]]]]}""")]
    public void Ambiguous_or_malformed_requests_do_not_trigger_operations(string input) =>
        Assert.Empty(ControlProtocol.ParseCommand(input));

    [Theory]
    [InlineData("stop", false, false, false, false, true)]
    [InlineData("stop", false, false, true, false, false)]
    [InlineData("stop", false, true, false, false, false)]
    [InlineData("stop", false, false, false, true, false)]
    [InlineData("status", false, false, false, true, true)]
    [InlineData("start", true, false, false, false, true)]
    [InlineData("start", false, false, false, false, false)]
    [InlineData("", false, false, false, false, false)]
    public void Reply_reflects_the_actual_outcome(string cmd, bool active, bool starting, bool restoring, bool pending, bool ok)
    {
        using var reply = JsonDocument.Parse(ControlProtocol.Result(cmd, active, starting, restoring, pending, "xboxMode", "1.0"));
        var obj = reply.RootElement;
        Assert.Equal(ok, obj.GetProperty("ok").GetBoolean());
        Assert.Equal(!ok, obj.TryGetProperty("error", out _));
        Assert.Equal(pending, obj.TryGetProperty("restorePending", out var value) && value.GetBoolean());
    }

    [Fact]
    public async Task A_timed_out_UI_callback_cannot_start_a_session_later()
    {
        Action? queued = null;
        var called = false;
        using var cancel = new CancellationTokenSource();
        var result = UiDispatch.RequestAsync(action => { queued = action; return true; },
            () => Task.FromResult(called = true), cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        queued!();
        Assert.False(called);
    }

    [Fact]
    public async Task An_in_flight_UI_operation_may_finish_safely_after_the_client_times_out()
    {
        using var cancel = new CancellationTokenSource();
        var work = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = UiDispatch.RequestAsync(action => { action(); return true; }, () => work.Task, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        work.SetResult(true);
        Assert.True(await work.Task);
    }

    [Fact]
    public async Task A_closed_dispatcher_or_throwing_handler_is_reported()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            UiDispatch.RequestAsync(_ => false, () => Task.FromResult(1), default));
        await Assert.ThrowsAsync<IOException>(() =>
            UiDispatch.RequestAsync<int>(a => { a(); return true; }, () => throw new IOException(), default));
        Assert.Equal(42, await UiDispatch.RequestAsync(a => { a(); return true; }, () => Task.FromResult(42), default));
    }
}
