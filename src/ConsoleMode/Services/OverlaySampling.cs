namespace ConsoleMode.Services;

/// <summary>Keep a warm monitor across a single missed write. If the OSD stays
/// unavailable, release the native counters and retry only the slot, up to 10 s apart.</summary>
internal static class OverlaySampling
{
    private const int MaxRetryMs = 10_000;

    public static void Run<T>(GamingResources resources, Func<int, bool> wait, Func<T> open,
        Func<T, bool> publish, Func<bool> tryResume) where T : IDisposable
    {
        while (true)
        {
            using (var monitor = open())
            {
                var missed = false;
                var delay = GamingResources.FirstSampleMs;
                while (true)
                {
                    if (!wait(delay)) return;
                    var written = publish(monitor);
                    if (!written && missed) break;
                    missed = !written;
                    delay = resources.HardwareIntervalMs;
                }
            }

            var retry = resources.HardwareIntervalMs;
            while (true)
            {
                if (!wait(retry)) return;
                if (tryResume()) break;
                retry = Math.Min(MaxRetryMs, retry * 2);
            }
        }
    }
}
