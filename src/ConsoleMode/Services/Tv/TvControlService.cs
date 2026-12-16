using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>
/// Turns the TV on / to the PC's input when console mode starts and, optionally, puts it in
/// standby after the restore. Samsung preparation must succeed before the engine changes displays.
/// Android control remains best effort; display readiness is checked by the engine.
/// </summary>
public sealed class TvControlService
{
    /// <summary>Enough for a TV waking from deep standby (Wake-on-LAN) to answer.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(90);

    /// <summary>Settings → Test: time to press "Allow" on the TV the first time.</summary>
    public static readonly TimeSpan PairingTimeout = TimeSpan.FromSeconds(60);

    public static ITvController? Create(string provider) => provider switch
    {
        TvControlConfig.AndroidTv => new AndroidTvController(),
        TvControlConfig.Samsung => new SamsungTvController(WakeOnLan.SendAsync, SamsungInputService.SelectAsync,
            standby: SamsungInputService.StandbyAsync),
        _ => null
    };

    /// <summary>Settings → Test. Throws <see cref="TvControlException"/> with a message for the user.</summary>
    public async Task TestAsync(TvControlConfig config, CancellationToken ct)
    {
        var controller = Create(config.Provider) ?? throw new TvControlException(LocalizationService.Get("TvNotConfigured"));
        AppLog.Write($"TV: teste ({config.Provider})");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var wait = config.Provider == TvControlConfig.Samsung ? SamsungPreferences.For(config).ConfirmationSeconds : 0;
        timeoutCts.CancelAfter(wait > 0 ? TimeSpan.FromSeconds(110 + 2 * wait) : TestTimeout);
        try
        {
            await controller.TurnOnAsync(config, PairingTimeout, timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TvControlException(LocalizationService.Get("TvTestTimedOut"));
        }
        finally
        {
            if (config.Provider == TvControlConfig.Samsung)
                AppLog.Write($"evento=tv etapa={config.SamsungProgress} envios={config.SamsungAttemptsSent} cancelada={ct.IsCancellationRequested}");
        }
    }

    /// <summary>Samsung errors abort before displays change; an explicit session start may pair once.</summary>
    public void TurnOn(TvControlConfig config, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (config.Provider == TvControlConfig.Samsung)
        {
            Task.Run(() => TestAsync(config, token), token).GetAwaiter().GetResult();
            return;
        }
        Run(config, "ligar", StartTimeout, (c, tv, ct) => c.TurnOnAsync(tv, TimeSpan.FromSeconds(10), ct), token);
    }

    /// <summary>Called by the engine after the restore (the user's command, then standby if on); never throws.</summary>
    public void Restore(TvControlConfig config) =>
        Run(config, "voltar ao PC", StopTimeout, (c, tv, ct) => c.RestoreAsync(tv, ct));

    private static void Run(TvControlConfig config, string action, TimeSpan timeout,
        Func<ITvController, TvControlConfig, CancellationToken, Task> work, CancellationToken token = default)
    {
        var controller = Create(config.Provider);
        if (controller is null) return;
        var started = DateTime.UtcNow;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(timeout);
            Task.Run(() => work(controller, config, cts.Token), cts.Token).GetAwaiter().GetResult();
            if (config.Provider == TvControlConfig.Samsung) return; // The TV reports whether it confirmed standby.
            AppLog.Write($"TV: {action} ({config.Provider}) ok em {(DateTime.UtcNow - started).TotalSeconds:0.0}s");
        }
        catch (OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            AppLog.Write($"TV: {action} ({config.Provider}) sem resposta em {timeout.TotalSeconds:0}s");
        }
        catch (Exception ex)
        {
            AppLog.Write($"TV: {action} ({config.Provider}) falhou: {ex.Message}");
        }
    }
}
