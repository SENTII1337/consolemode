using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>Windows lifetime wrapper; the XML/journal implementation is portable and tested separately.</summary>
public sealed class Rdr2DisplayService
{
    private readonly object _gate = new();
    private Rdr2DisplaySync? _sync;
    private Timer? _restoreTimer;
    private const int CheckGameMs = 2_000;
    private int _retryMs = CheckGameMs;
    private bool _waitingForGame;
    private string? _lastError;

    private Rdr2DisplaySync Sync => _sync ??= new Rdr2DisplaySync(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Rockstar Games", "Red Dead Redemption 2", "Settings", "system.xml"),
        Path.Combine(AppPaths.DataDir, "rdr2_video_backup.json"), IsRunning);

    public bool IsRestorePending
    {
        get
        {
            lock (_gate)
            {
                try { return Sync.IsRestorePending; }
                catch { return Sync.HasBackup; }
            }
        }
    }

    public void Prepare(string monitor, SavedDisplayMode? gameOverride)
    {
        lock (_gate)
        {
            try
            {
                if (Sync.HasBackup)
                {
                    AppLog.Write("RDR2: cópia anterior preservada, preparo ignorado");
                    RequestRestore();
                    return;
                }
                var mode = NativeWindows.GetCurrentDisplayMode(monitor);
                if (mode is null || mode.Width <= 0 || mode.Height <= 0 || mode.Frequency <= 0)
                    throw new Rdr2SettingsException("Rdr2SettingsInvalid");
                if (gameOverride is { Width: > 0, Height: > 0 }
                    && !DisplayModeMatch.IsSame(gameOverride.Width, gameOverride.Height,
                        gameOverride.Frequency > 0 ? gameOverride.Frequency : mode.Frequency,
                        mode.Width, mode.Height, mode.Frequency))
                    AppLog.Write("RDR2: perfil posterior diferente, usando o modo confirmado pelo Windows");
                if (Sync.Prepare(mode.Width, mode.Height, mode.Frequency))
                    AppLog.Write($"RDR2: vídeo preparado em {mode.Width}x{mode.Height}@{mode.Frequency}");
                else AppLog.Write("RDR2: modo já corresponde ao Windows, sem gravação");
            }
            catch (Exception ex)
            {
                var reason = ex is Rdr2SettingsException settings ? settings.MessageKey : ex.GetType().Name;
                AppLog.Write($"RDR2: preparo ignorado ({reason}), continuando a sessão");
                if (_sync?.HasBackup == true) RequestRestore();
            }
        }
    }

    /// <summary>Also called at startup, even when the display journal is gone.</summary>
    public void RequestRestore()
    {
        lock (_gate)
        {
            try
            {
                var hadBackup = Sync.HasBackup;
                if (Sync.RequestRestore())
                {
                    if (hadBackup) AppLog.Write("RDR2: configuração de vídeo do PC restaurada");
                    StopTimer();
                    return;
                }
                _waitingForGame = true;
                _retryMs = CheckGameMs;
                AppLog.Write("RDR2: restauração de vídeo adiada até o jogo fechar");
            }
            catch (Exception ex) { LogError(ex); }
            if (!Sync.HasBackup) { StopTimer(); return; }
            if (_restoreTimer is null)
            {
                Timer? timer = null;
                timer = new Timer(_ => RestoreTick(timer!));
                _restoreTimer = timer;
            }
            _restoreTimer.Change(_retryMs, Timeout.Infinite);
        }
    }

    private void RestoreTick(Timer timer)
    {
        lock (_gate)
        {
            // Dispose cannot retract an already queued callback from an older session.
            if (timer != _restoreTimer) return;
            try
            {
                // While the game is writing its XML, avoid opening either file.
                // On exit revalidate both files and check for a restarted game.
                if (!_waitingForGame || !IsRunning())
                {
                    if (Sync.RequestRestore())
                    {
                        AppLog.Write("RDR2: restauração pendente de vídeo concluída");
                        StopTimer();
                        return;
                    }
                    _waitingForGame = true;
                }
                _retryMs = CheckGameMs;
            }
            catch (Exception ex)
            {
                LogError(ex);
                _retryMs = Math.Min(60_000, _retryMs * 2);
            }
            // Slow or unavailable Documents folders must not queue a backlog of retries.
            timer.Change(_retryMs, Timeout.Infinite);
        }
    }

    private void StopTimer()
    {
        _restoreTimer?.Dispose();
        _restoreTimer = null;
        _waitingForGame = false;
        _retryMs = CheckGameMs;
        _lastError = null;
    }

    private void LogError(Exception ex)
    {
        var error = ex is Rdr2SettingsException settings ? settings.MessageKey : ex.GetType().Name + ": " + ex.Message;
        if (_lastError == error) return;
        _lastError = error;
        AppLog.Write($"RDR2: restauração de vídeo não concluída; cópia mantida ({error})");
    }

    private static bool IsRunning() => ProcessCatalog.IsRunning("RDR2");
}
