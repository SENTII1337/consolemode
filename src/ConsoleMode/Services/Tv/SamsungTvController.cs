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
    private readonly Func<TvControlConfig, TimeSpan, CancellationToken, Task>? _select;

    public SamsungTvController() : this(WakeOnLan.SendAsync) { }

    public SamsungTvController(Func<byte[], CancellationToken, Task> send,
        Func<TvControlConfig, TimeSpan, CancellationToken, Task>? select = null)
    {
        _send = send;
        _select = select;
    }

    public async Task TurnOnAsync(TvControlConfig config, TimeSpan approvalTimeout, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!WakeOnLan.TryParseMac(config.MacAddress, out var mac)
            || mac.All(b => b == 0) || (mac[0] & 1) != 0)
            throw new TvControlException(LocalizationService.Get("TvSamsungMacInvalid"));

        config.SamsungDetectedInput = null;
        config.SamsungConnectionUpdated = false;
        await _send(mac, ct);
        if (!string.IsNullOrWhiteSpace(config.SamsungHost) && _select is not null)
            await _select(config, approvalTimeout, ct);
    }

    // Ignore Android-specific settings retained when switching providers.
    public Task RestoreAsync(TvControlConfig config, CancellationToken ct) => Task.CompletedTask;
}
