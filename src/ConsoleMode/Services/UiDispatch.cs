namespace ConsoleMode.Services;

/// <summary>Wait on a session worker for a dispatcher action. A late callback must never
/// signal a disposed wait handle, or open a confirmation after the rollback started.</summary>
internal static class UiDispatch
{
    public static bool TryRun(Func<Action, bool> enqueue, Action action, TimeSpan timeout, bool keepQueued = false)
    {
        var done = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!enqueue(() =>
        {
            if (done.Task.IsCompleted) return;
            try
            {
                action();
                done.TrySetResult(null);
            }
            catch (Exception ex) { done.TrySetResult(ex); }
        })) return false;

        if (!done.Task.Wait(timeout))
        {
            // Cleanup such as closing the black curtains still needs to run once the UI resumes.
            if (!keepQueued) done.TrySetResult(null);
            return false;
        }
        if (done.Task.Result is { } error)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        return true;
    }
}
