using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class UiDispatchTests
{
    [Fact]
    public void Rejected_dispatch_does_not_run_on_the_worker()
    {
        var ran = false;
        Assert.False(UiDispatch.TryRun(_ => false, () => ran = true, TimeSpan.Zero));
        Assert.False(ran);
    }

    [Fact]
    public void Late_dispatch_cannot_show_a_prompt_after_rollback()
    {
        Action? queued = null;
        var shown = false;
        Assert.False(UiDispatch.TryRun(callback => { queued = callback; return true; }, () => shown = true, TimeSpan.Zero));
        queued!();
        Assert.False(shown);
    }

    [Fact]
    public void Cleanup_can_still_run_on_a_delayed_dispatcher()
    {
        Action? queued = null;
        var closed = false;
        Assert.False(UiDispatch.TryRun(callback => { queued = callback; return true; }, () => closed = true,
            TimeSpan.Zero, keepQueued: true));
        queued!();
        Assert.True(closed);
    }

    [Fact]
    public void A_stalled_ui_drops_setup_but_preserves_cleanup_in_queue_order()
    {
        var queue = new Queue<Action>();
        var calls = new List<string>();
        bool Enqueue(Action action) { queue.Enqueue(action); return true; }
        bool Dispatch(string name, bool cleanup = false) =>
            UiDispatch.TryRun(Enqueue, () => calls.Add(name), TimeSpan.Zero, cleanup);

        Assert.False(Dispatch("cover displays"));
        Assert.False(Dispatch("start watcher"));
        Assert.False(Dispatch("prepare quiet mode"));
        Assert.False(Dispatch("close curtains", cleanup: true));
        Assert.False(Dispatch("restore quiet mode", cleanup: true));
        Assert.False(Dispatch("stop watcher", cleanup: true));
        while (queue.TryDequeue(out var callback)) callback();
        Assert.Equal(["close curtains", "restore quiet mode", "stop watcher"], calls);
    }

    [Fact]
    public void Dispatch_requires_successful_completion()
    {
        var calls = 0;
        Assert.True(UiDispatch.TryRun(Immediately, () => calls++, TimeSpan.Zero));
        Assert.Equal(1, calls);
        var failure = new InvalidOperationException("prompt");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            UiDispatch.TryRun(Immediately, () => throw failure, TimeSpan.Zero)));
    }

    [Fact]
    public async Task An_action_already_showing_can_finish_after_the_worker_times_out()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? dispatched = null;
        bool Enqueue(Action callback)
        {
            dispatched = Task.Run(callback);
            started.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            return true;
        }

        try
        {
            Assert.False(UiDispatch.TryRun(Enqueue, () =>
            {
                started.SetResult();
                resume.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            }, TimeSpan.Zero));
        }
        finally { resume.TrySetResult(); }
        await dispatched!;
    }

    private static bool Immediately(Action callback)
    {
        callback();
        return true;
    }
}
