namespace ConsoleMode.Services;

/// <summary>Keep the settings row and the install action on the same check result.
/// A skipped release is still visible in settings, but only a manual check reopens it.</summary>
internal sealed record UpdateNotice
{
    private enum State { Idle, Searching, Latest, Available, Failed }
    private readonly State _state;
    internal UpdateInfo? Release { get; }
    internal bool Open { get; }

    private UpdateNotice(State state, UpdateInfo? release = null, bool open = false) =>
        (_state, Release, Open) = (state, release, open);

    internal static readonly UpdateNotice Idle = new(State.Idle);
    internal static readonly UpdateNotice Searching = new(State.Searching);
    internal static readonly UpdateNotice Failed = new(State.Failed);

    internal static UpdateNotice Result(UpdateInfo? update, bool manual, string? skipped, bool allowPrereleases)
    {
        if (update is null) return new(State.Latest);
        // The channel may have changed while the feed was being downloaded.
        if (update.IsPrerelease && !allowPrereleases) return Idle;
        return new(State.Available, update, manual || !string.Equals(update.Version, skipped, StringComparison.OrdinalIgnoreCase));
    }

    internal string StatusText(string install) => _state switch
    {
        State.Searching => LocalizationService.Get("SearchingUpdates"),
        State.Latest => LocalizationService.Get("LatestVersionStatus", install),
        State.Available when Release is { } update => LocalizationService.Get("UpdateAvailableStatus", install, update.Version),
        State.Failed => LocalizationService.Get("UpdateCheckFailedStatus", install),
        _ => install
    };
}
