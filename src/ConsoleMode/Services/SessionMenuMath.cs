namespace ConsoleMode.Services;

/// <summary>Small pure rules behind the session menu, kept apart so they're tested.</summary>
public static class SessionMenuMath
{
    public const int VolumeStep = 5;

    public static int StepVolume(int current, int direction) =>
        Math.Clamp(current + Math.Sign(direction) * VolumeStep, 0, 100);

    /// <summary>The wall clock and elapsed time display minutes. Wake on whichever
    /// minute changes first. Avoid a tight loop just before a boundary.</summary>
    public static TimeSpan NextHeaderDelay(DateTime now, DateTime? started = null)
    {
        const long minute = TimeSpan.TicksPerMinute;
        var ticks = minute - now.Ticks % minute;
        if (started is { } start && start <= now)
            ticks = Math.Min(ticks, minute - (now - start).Ticks % minute);
        return TimeSpan.FromTicks(Math.Max(ticks, 50 * TimeSpan.TicksPerMillisecond));
    }

    /// <summary>"12 min" under an hour, "1 h 05 min" after.</summary>
    public static string FormatElapsed(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        return elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours} h {elapsed.Minutes:00} min"
            : $"{(int)elapsed.TotalMinutes} min";
    }

    /// <summary>RTSS: back up the user's settings only the first time we touch them in a session.</summary>
    public static bool NeedsRtssBackup(bool limitAlreadyApplied) => !limitAlreadyApplied;
}
