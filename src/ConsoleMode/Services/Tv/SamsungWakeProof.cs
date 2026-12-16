using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>Keep HTTPS scoped to the same endpoint and the first certificate
/// observed for this session, including new TCP connections on port 1516.</summary>
internal sealed class SamsungSessionCertificate(Uri endpoint, string? expected = null)
{
    internal string? Fingerprint { get; private set; } = expected;

    internal bool Accept(Uri? uri, string fingerprint)
    {
        if (uri != endpoint || fingerprint.Length != 64 || !fingerprint.All(char.IsAsciiHexDigit)) return false;
        Fingerprint ??= fingerprint;
        return fingerprint == Fingerprint;
    }
}

/// <summary>One verified wake, for one live session. Never serialized, never
/// reconstructed from a journal and never granted by a WoL send alone.</summary>
internal sealed class SamsungWakeProof
{
    private readonly string _identity, _host, _screen;
    internal string Fingerprint { get; }
    internal int Input { get; }
    internal bool Armed { get; private set; }
    private int _consumed;
    private string? _devicePath;

    private SamsungWakeProof(TvControlConfig tv, string fingerprint, int input)
    {
        _identity = tv.SamsungDeviceId;
        _host = tv.SamsungHost;
        _screen = tv.SamsungMonitorId;
        Fingerprint = fingerprint;
        Input = input;
    }

    internal static SamsungWakeProof? Create(TvControlConfig tv, string observedId, string? fingerprint,
        bool confirmedWake)
    {
        if (!confirmedWake || tv.Provider != TvControlConfig.Samsung || !SamsungPreferences.For(tv).StandbyAfterWake
            || tv.SamsungProgress != SamsungStage.InputConfirmed || tv.SamsungDetectedInput is not (>= 1 and <= 4)
            || string.IsNullOrWhiteSpace(observedId) || tv.SamsungDeviceId != observedId
            || !SamsungDiscovery.IsLocalHost(tv.SamsungHost) || string.IsNullOrWhiteSpace(tv.SamsungMonitorId)
            || fingerprint is not { Length: 64 } || !fingerprint.All(char.IsAsciiHexDigit)) return null;
        return new(tv, fingerprint, tv.SamsungDetectedInput.Value);
    }

    internal void Arm(MonitorInfo gameScreen)
    {
        Armed = gameScreen.IsActive && !gameScreen.IsSavedOnly && gameScreen.IsPrimary
            && gameScreen.ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase)
            && gameScreen.StableId.Equals(_screen, StringComparison.OrdinalIgnoreCase)
            && (gameScreen.HdmiInput is null || gameScreen.HdmiInput == Input);
        _devicePath = Armed ? gameScreen.DevicePath : null;
    }

    internal bool HasRestoredDesktop(IEnumerable<MonitorInfo> screens)
    {
        if (!Armed) return false;
        // A transient HDMI change can leave multiple primary flags or only a reusable GDI name.
        var primary = screens.Where(s => s.IsActive && s.IsPrimary && !s.IsSavedOnly).Take(2).ToArray();
        return primary.Length == 1 && primary[0].ActiveLayout is { Width: > 0, Height: > 0 }
            && !primary[0].Matches(_screen)
            && (!string.IsNullOrWhiteSpace(primary[0].MonitorId) || !string.IsNullOrWhiteSpace(primary[0].ShortId))
            && (string.IsNullOrWhiteSpace(_devicePath)
                || !string.Equals(_devicePath, primary[0].DevicePath, StringComparison.OrdinalIgnoreCase));
    }

    internal bool Consume(TvControlConfig tv) => Interlocked.Exchange(ref _consumed, 1) == 0
        && Armed && tv.Provider == TvControlConfig.Samsung && SamsungPreferences.For(tv).StandbyAfterWake
        && tv.SamsungDeviceId == _identity && tv.SamsungHost == _host && tv.SamsungMonitorId == _screen
        && tv.SamsungDetectedInput == Input;

    internal bool Matches(SamsungDiscoveredTv? tv) =>
        tv is not null && tv.Host == _host && tv.DeviceId == _identity;
}
