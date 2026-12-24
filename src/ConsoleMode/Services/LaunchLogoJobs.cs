namespace ConsoleMode.Services;

/// <summary>Two readers across all Home refreshes. A hidden or rebuilt view
/// retires its batch, including work still waiting for a reader.</summary>
internal sealed class LaunchLogoJobs
{
    private readonly SemaphoreSlim _slots = new(2, 2);
    private int _version;

    public int Invalidate() => Interlocked.Increment(ref _version);
    public bool IsCurrent(int version) => version == Volatile.Read(ref _version);

    internal static int PixelSize(double scale)
    {
        // 80 px on the tile in focus, the largest place a logo is drawn. Its source is at most 256 px.
        if (!double.IsFinite(scale) || scale <= 0) return 0;
        return (int)Math.Clamp(Math.Ceiling(80 * scale), 1, 256);
    }

    public Task RunAsync<T>(int version, IReadOnlyList<T> jobs, Func<T, Task> run)
    {
        var index = -1;
        async Task ReadNext()
        {
            while (IsCurrent(version))
            {
                var job = Interlocked.Increment(ref index);
                if (job >= jobs.Count) break;
                await _slots.WaitAsync();
                try
                {
                    if (IsCurrent(version)) await run(jobs[job]);
                }
                finally { _slots.Release(); }
            }
        }
        return Task.WhenAll(ReadNext(), ReadNext());
    }
}
