namespace ConsoleMode.Services;

/// <summary>Publish complete profiles and discard a read that completed after disable, stop or launcher change.</summary>
internal sealed class LauncherPointerSession
{
    private readonly object _gate = new();
    private LauncherPointerProfile? _profile;
    private bool _steam, _enabled;
    private long _generation;
    internal LauncherPointerProfile? Profile { get { lock (_gate) return _profile; } }
    internal bool Enabled { get { lock (_gate) return _steam ? _enabled : _profile is not null; } }
    internal void BeginSteam(bool enabled)
    { lock (_gate) { _generation++; _steam = true; _enabled = enabled; _profile = null; } }
    internal void Direct(LauncherPointerProfile? profile)
    { lock (_gate) { _generation++; _steam = false; _profile = profile; } }
    internal void SetEnabled(bool enabled)
    { lock (_gate) { _generation++; _enabled = enabled; if (_steam && !enabled) _profile = null; } }
    internal void Refresh(Func<LauncherPointerProfile?> read)
    {
        long generation;
        lock (_gate) { if (!_steam || !_enabled) return; generation = _generation; }
        var profile = read();
        lock (_gate)
            if (_steam && _enabled && _generation == generation) _profile = profile;
    }
}
