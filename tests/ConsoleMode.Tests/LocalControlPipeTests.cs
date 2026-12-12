using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LocalControlPipeTests
{
    [Fact]
    public async Task Isolated_windows_pipe_can_answer_while_another_client_is_idle_and_close_both()
    {
        if (!OperatingSystem.IsWindows()) return;
        var name = "ConsoleMode.Tests." + Guid.NewGuid().ToString("N");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var errors = new ConcurrentQueue<string>();
        var requests = new ConcurrentQueue<string>();
        using var server = new LocalControlPipe(name, (cmd, _) =>
        {
            requests.Enqueue(cmd);
            return Task.FromResult(cmd);
        }, errors.Enqueue);
        using var idle = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await idle.ConnectAsync(limit.Token);
        using var active = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await active.ConnectAsync(limit.Token);
        await active.WriteAsync(Encoding.UTF8.GetBytes("{\"cmd\":\"sta"), limit.Token);
        await active.WriteAsync(Encoding.UTF8.GetBytes("tus\"}\r\n"), limit.Token);
        using var reader = new StreamReader(active);
        Assert.Equal("status", await reader.ReadLineAsync(limit.Token));
        server.Dispose();
        server.Dispose();
        await server.Completion.WaitAsync(limit.Token);
        Assert.Equal(["status"], requests);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Windows_listener_releases_capacity_and_cancels_pending_handlers_on_shutdown()
    {
        if (!OperatingSystem.IsWindows()) return;
        var name = "ConsoleMode.Tests." + Guid.NewGuid().ToString("N");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errors = new ConcurrentQueue<string>();
        using var server = new LocalControlPipe(name, async (cmd, token) =>
        {
            if (cmd == "show")
            {
                started.TrySetResult();
                await Task.Delay(Timeout.Infinite, token);
            }
            return "ok";
        }, errors.Enqueue);

        // Repeated short requests leave the listener usable.
        for (var i = 0; i < LocalControlPipe.MaxClients + 2; i++)
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(limit.Token);
            await client.WriteAsync("{\"cmd\":\"status\"}\n"u8.ToArray(), limit.Token);
            using var reader = new StreamReader(client);
            Assert.Equal("ok", await reader.ReadLineAsync(limit.Token));
        }
        using var last = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await last.ConnectAsync(limit.Token);
        await last.WriteAsync("{\"cmd\":\"show\"}\n"u8.ToArray(), limit.Token);
        await started.Task.WaitAsync(limit.Token);
        server.Dispose();
        await server.Completion.WaitAsync(limit.Token);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Eight_simultaneous_requests_can_all_finish_and_a_waiting_client_is_served_next()
    {
        if (!OperatingSystem.IsWindows()) return;
        var name = "ConsoleMode.Tests." + Guid.NewGuid().ToString("N");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var full = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        var errors = new ConcurrentQueue<string>();
        using var server = new LocalControlPipe(name, async (cmd, token) =>
        {
            if (Interlocked.Increment(ref entered) == LocalControlPipe.MaxClients) full.TrySetResult();
            await release.Task.WaitAsync(token);
            return cmd;
        }, errors.Enqueue);

        async Task<string?> QueryAsync()
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(limit.Token);
            await client.WriteAsync("{\"cmd\":\"status\"}\n"u8.ToArray(), limit.Token);
            using var reader = new StreamReader(client);
            return await reader.ReadLineAsync(limit.Token);
        }

        var first = Enumerable.Range(0, LocalControlPipe.MaxClients).Select(_ => QueryAsync()).ToArray();
        await full.Task.WaitAsync(limit.Token);
        var waiting = QueryAsync();
        Assert.Equal(LocalControlPipe.MaxClients, Volatile.Read(ref entered));
        release.SetResult();
        Assert.All(await Task.WhenAll(first.Append(waiting)), reply => Assert.Equal("status", reply));
        Assert.Equal(LocalControlPipe.MaxClients + 1, entered);
        Assert.Empty(errors);
    }
}
