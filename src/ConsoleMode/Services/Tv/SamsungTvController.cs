using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>
/// Samsung Tizen integration (including the Q77D). Always sends WoL:
/// a network service answering in standby does not mean the panel is on.
/// Optional IP Remote selection follows WoL; WoL itself has no acknowledgement.
/// </summary>
public sealed class SamsungTvController : ITvController
{
    private readonly Func<byte[], CancellationToken, Task> _send;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<TvControlConfig, CancellationToken, Task>? _standby;
    private readonly Func<TvControlConfig, TimeSpan, CancellationToken, Task>? _select;

    public SamsungTvController() : this(WakeOnLan.SendAsync) { }

    public SamsungTvController(Func<byte[], CancellationToken, Task> send,
        Func<TvControlConfig, TimeSpan, CancellationToken, Task>? select = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<TvControlConfig, CancellationToken, Task>? standby = null)
    {
        _send = send;
        _delay = delay ?? Task.Delay;
        _select = select;
        _standby = standby;
    }

    public async Task TurnOnAsync(TvControlConfig config, TimeSpan approvalTimeout, CancellationToken ct)
    {
        config.SamsungWake = null;
        config.SamsungProgress = SamsungStage.None;
        config.SamsungAttemptsSent = 0;
        config.SamsungDetectedInput = null;
        config.SamsungConnectionUpdated = false;
        ct.ThrowIfCancellationRequested();
        if (!WakeOnLan.TryParseMac(config.MacAddress, out var mac)
            || mac.All(b => b == 0) || (mac[0] & 1) != 0)
            throw new TvControlException(LocalizationService.Get("TvSamsungMacInvalid"));

        // One attempt preserves the original 3 bursts on UDP 7 and 9.
        // Never repeat pairing or the HDMI setter because a WoL packet was lost.
        var attempts = SamsungPreferences.For(config).WakeAttempts;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            if (attempt > 1) await _delay(TimeSpan.FromMilliseconds(800), ct);
            ct.ThrowIfCancellationRequested();
            try
            {
                await _send(mac, ct);
                config.SamsungAttemptsSent++;
                config.SamsungProgress = SamsungStage.WakeSent;
            }
            catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException
                && (attempt < attempts || config.SamsungAttemptsSent > 0)) { }
        }
        ct.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(config.SamsungHost) && _select is not null)
            await _select(config, approvalTimeout, ct);
    }

    // Ignore Android-specific settings retained when switching providers.
    public Task RestoreAsync(TvControlConfig config, CancellationToken ct)
    {
        if (_standby is null || config.SamsungWake?.Consume(config) != true) return Task.CompletedTask;
        ct.ThrowIfCancellationRequested();
        return _standby(config, ct);
    }
}
