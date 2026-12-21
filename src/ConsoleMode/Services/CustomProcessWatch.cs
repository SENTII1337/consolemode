namespace ConsoleMode.Services;

internal interface IWatchedProcess : IDisposable
{
    int Id { get; }
    long Created { get; }
    string Image { get; }
    bool IsRunning { get; }
}

/// <summary>One instance per custom launch. A healthy process needs no name or tree scans.
/// A named process may appear late. Tree searches are only for automatic hand-offs.</summary>
internal sealed class CustomProcessWatch(long started, Func<string, int[]> find, Func<int, IWatchedProcess?> open,
    Func<List<(int Pid, int ParentPid, string Name)>> snapshot, string? launchImage = null, IReadOnlyList<string>? gameImages = null) : IDisposable
{
    private static readonly int[] ScanAfterMs = [0, 2_000, 6_000, 15_000, 30_000, 60_000];
    private long? _firstMiss;
    private int _scans;
    private int _windowProbes;
    private long _nextWindowProbe;
    private string? _image;
    private GameKey? _profile;
    internal IWatchedProcess? Current { get; private set; }

    internal GameKey? Profile(bool explicitlyNamed, bool fromLibrary = false)
    {
        if (Current is not { IsRunning: true } process) return null;
        // A direct library launch authorizes its own verified image, never a helper
        // or a child with the same filename. Explicit watch rules stay unchanged.
        if (!explicitlyNamed && !(gameImages?.Contains(process.Image, StringComparer.OrdinalIgnoreCase) == true) && !(fromLibrary && string.Equals(process.Image, launchImage, StringComparison.OrdinalIgnoreCase)))
            return null;
        return _profile ??= GameKey.Program(process.Image);
    }

    internal bool Observe(string name, int? preferred)
    {
        if (Current?.IsRunning == true) return true;
        ReleaseCurrent();
        if (gameImages is { Count: > 0 }) return ObserveGameImages();
        var ids = find(name);
        if (ids.Length == 0) return false;
        int? id = preferred is { } pid && ids.Contains(pid) ? pid : ids.Length == 1 ? ids[0] : null;
        // Ambiguous or protected processes can keep the session open by name,
        // but never move an arbitrary window or trigger an instance-specific profile.
        if (id is null) return true;
        var candidate = open(id.Value);
        if (candidate is null) return true;
        if (!Matches(candidate, id.Value, name)
            || _image is not null && !string.Equals(candidate.Image, _image, StringComparison.OrdinalIgnoreCase)
            // A single-instance app can forward to its already running copy. Accept
            // that copy only on initial launch and only at the exact configured path.
            || preferred.HasValue && candidate.Created < started
                && (_image is not null || !string.Equals(candidate.Image, launchImage, StringComparison.OrdinalIgnoreCase)))
        {
            candidate.Dispose();
            return false;
        }
        Current = candidate;
        _image = candidate.Image;
        return true;
    }

    private bool ObserveGameImages()
    {
        var seen = new HashSet<int>();
        var candidates = new List<IWatchedProcess>();
        try
        {
            foreach (var image in gameImages!)
                foreach (var id in find(CustomApp.NormalizeProcessName(image)))
                {
                    if (!seen.Add(id)) continue;
                    var candidate = open(id);
                    if (candidate is null) continue;
                    if (candidate.Id != id || !candidate.IsRunning || candidate.Created <= 0
                        || !gameImages.Contains(candidate.Image, StringComparer.OrdinalIgnoreCase)
                        || _image is not null && !string.Equals(_image, candidate.Image, StringComparison.OrdinalIgnoreCase))
                    { candidate.Dispose(); continue; }
                    candidates.Add(candidate);
                }
            if (candidates.Count != 1) return candidates.Count > 0;
            Current = candidates[0];
            _image = Current.Image;
            candidates.Clear();
            return true;
        }
        finally { foreach (var candidate in candidates) candidate.Dispose(); }
    }

    internal string? Follow(int parentId, string originalName, long now)
    {
        if (Current is not null || _scans == ScanAfterMs.Length) return null;
        _firstMiss ??= now;
        if (now - _firstMiss < ScanAfterMs[_scans]) return null;
        _scans++;
        var child = CustomApp.FindHandOff(snapshot(), parentId);
        if (child is not { } target || target.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase)) return null;
        var candidate = open(target.Id);
        if (candidate is null) return null;
        if (!Matches(candidate, target.Id, target.Name) || candidate.Created < started)
        {
            candidate.Dispose();
            return null;
        }
        Current = candidate;
        _image = candidate.Image;
        return target.Name;
    }

    private static bool Matches(IWatchedProcess candidate, int id, string name) =>
        candidate.Id == id && candidate.Created > 0 && candidate.IsRunning
        && CustomApp.NormalizeProcessName(candidate.Image).Equals(name, StringComparison.OrdinalIgnoreCase);

    internal bool Owns(SwitchWindow? window) => Current is { IsRunning: true } process && window is not null
        && window.ProcessId == process.Id && window.Created == process.Created;

    internal bool ShouldFindWindow(long now)
    {
        if (Current is null || now < _nextWindowProbe) return false;
        if (++_windowProbes >= 8) _nextWindowProbe = now + 15_000;
        return true;
    }

    internal void WindowFound() => (_windowProbes, _nextWindowProbe) = (0, 0);

    private void ReleaseCurrent()
    {
        Current?.Dispose();
        Current = null;
        _profile = null;
        WindowFound();
    }

    public void Dispose() => ReleaseCurrent();
}
