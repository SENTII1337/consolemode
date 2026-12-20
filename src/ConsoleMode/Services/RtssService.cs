using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

public sealed class RtssService
{
    private volatile string? _path;

    internal RtssStatus Discover(string? custom)
    {
        string? path = null;
        bool running = false;
        try
        {
            path = RtssDiscovery.Find(custom);
            running = path != null && IsRunning();
        }
        catch (Exception ex) { AppLog.Write($"RTSS: detecção falhou ({ex.GetType().Name})"); }
        string? version = null;
        try { if (path != null) version = FileVersionInfo.GetVersionInfo(path).FileVersion; }
        catch (Exception ex) { AppLog.Write($"RTSS: versão indisponível ({ex.GetType().Name})"); }
        var state = new RtssStatus(path, version, running, AppPaths.HasRtssCli);
        _path = path;
        return state;
    }

    public bool IsInstalled => !string.IsNullOrWhiteSpace(GetInstallPath());
    public bool IsReady => IsInstalled && AppPaths.HasRtssCli;

    internal SessionFpsOptions ReadMenuOptions(bool preview) =>
        SessionFpsOptions.Read(preview, () => IsInstalled, () => AppPaths.HasRtssCli);

    public string? GetInstallPath() => _path is { } path && File.Exists(path) ? path : null;

    public bool IsRunning() => ProcessCatalog.IsRunning("RTSS") ||
        ProcessCatalog.IsRunning("RTSSHooksLoader64") || ProcessCatalog.IsRunning("RTSSHooksLoader");

    private readonly SemaphoreSlim _launch = new(1, 1);
    private readonly OverlayUpdates _updates = new();

    public bool EnsureRunning() => EnsureRunningAsync(null).GetAwaiter().GetResult();

    private async Task<bool> EnsureRunningAsync(long? generation)
    {
        await _launch.WaitAsync().ConfigureAwait(false);
        try
        {
            if (generation is { } id && !_updates.Current(id)) return false;
            return await StartIfMissingAsync(generation).ConfigureAwait(false);
        }
        finally { _launch.Release(); }
    }

    private async Task<bool> StartIfMissingAsync(long? generation)
    {
        if (IsRunning()) return true;
        var exe = GetInstallPath();
        if (exe is null || !RtssDiscovery.Validate(exe)) return false;
        try
        {
            bool Launch()
            {
                Process.Start(new ProcessStartInfo { FileName = exe, WindowStyle = ProcessWindowStyle.Hidden, UseShellExecute = true })?.Dispose();
                return true;
            }
            if (generation is { } id)
            {
                if (!_updates.Write(id, Launch) || !await _updates.WaitAsync(id, 1500).ConfigureAwait(false)) return false;
            }
            else
            {
                Launch();
                await Task.Delay(1500).ConfigureAwait(false);
            }
            return IsRunning();
        }
        catch
        {
            return false;
        }
    }

    private RtssLimitSession? _limits;
    private RtssLimitSession Limits => _limits ??= new RtssLimitSession(AppPaths.BackupRtssFpsFile,
        () => IsReady && EnsureRunning(), args => EmbeddedFiles.RunCli(AppPaths.RtssCliPath, args));

    public bool RestorePending => Limits.RestorePending;

    public OperationResult SetLimit(int fpsLimit, ConsoleRuntimeState state, bool preserveExternal = false)
    {
        try
        {
            if (!Limits.SetLimit(fpsLimit, state, preserveExternal))
                return new OperationResult { Success = false, Message = "Mantida a alteração externa do limite de FPS." };
            return new OperationResult { Success = true };
        }
        catch (Exception ex)
        {
            return new OperationResult { Success = false, Message = $"Falha ao aplicar limite no RTSS: {ex.Message}" };
        }
    }

    public void Restore(ConsoleRuntimeState state)
    {
        try { Limits.Restore(state); }
        catch (Exception ex) { AppLog.Write($"RTSS: restauração pendente: {ex.Message}"); }
    }

    public void BeginOverlay(string? style, FpsOverlayLayout? layout, bool lowResourceMode)
    {
        _ = _updates.BeginAsync(RtssOverlay.HidesOthers(style) && IsInstalled, layout,
            (generation, snapshot) => ApplyOverlayAsync(generation, style, snapshot, lowResourceMode));
    }

    /// <summary>Reserve on the UI thread, then coalesce rapid navigation before touching RTSS.</summary>
    public async Task ChangeOverlayAsync(string? style, FpsOverlayLayout? layout, bool lowResourceMode)
    {
        if (_updates.Request() is not { } generation) return;
        var snapshot = layout?.Snapshot();
        if (await _updates.WaitAsync(generation, 80).ConfigureAwait(false))
            await ApplyOverlayAsync(generation, style, snapshot, lowResourceMode).ConfigureAwait(false);
    }

    private HardwareSample? _lastSample;
    internal HardwareSample? TakeSample() => Interlocked.Exchange(ref _lastSample, null);

    public void StopOverlay()
    {
        _ = _updates.StopAsync(ClearOverlaySlot);
        TakeSample();
    }

    private async Task ApplyOverlayAsync(long generation, string? style, FpsOverlayLayout? layout, bool lowResourceMode)
    {
        if (!_updates.Current(generation)) return;
        try
        {
            var text = RtssOverlay.Text(style, layout);
            var hide = RtssOverlay.HidesOthers(style);
            if (text.Length == 0)
            {
                await _updates.ClearAsync(generation, ClearOverlaySlot).ConfigureAwait(false);
                // Off never starts RTSS solely to hide something that isn't there.
                if (hide && _updates.Current(generation) && IsRunning()) HideAfterburner(generation);
                return;
            }

            if (await EnsureRunningAsync(generation).ConfigureAwait(false))
            {
                // Shared memory may take a moment to appear after RTSS starts.
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    if (_updates.Write(generation, () => WriteOverlaySlot(text)))
                    {
                        if (hide) HideAfterburner(generation);
                        if (RtssOverlay.NeedsHardware(style, layout))
                            new Thread(() => TickOverlay(generation, style, layout, text, new GamingResources(lowResourceMode)))
                                { IsBackground = true, Name = "RTSS counter" }.Start();
                        return;
                    }
                    if (attempt < 9 && !await _updates.WaitAsync(generation, 300).ConfigureAwait(false)) return;
                }
            }
            if (_updates.Current(generation)) AppLog.Write("RTSS: o contador de FPS não pôde ser exibido");
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: não foi possível aplicar o contador de FPS: {ex.Message}");
        }
    }

    private void TickOverlay(long generation, string? style, FpsOverlayLayout? layout, string initialText, GamingResources resources)
    {
        try
        {
            if (!_updates.Current(generation)) return;
            bool Publish(string text) => _updates.Write(generation, () => WriteOverlaySlot(text));
            OverlaySampling.Run(resources, delay => _updates.Wait(generation, delay),
                () => new HardwareMonitor(style, layout),
                monitor =>
                {
                    var sample = monitor.Sample();
                    if (!Publish(RtssOverlay.Text(style, layout, sample))) return false;
                    Interlocked.Exchange(ref _lastSample, sample);
                    return true;
                },
                () => Publish(initialText));
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: o contador parou de atualizar CPU/GPU: {ex.Message}");
        }
    }

    /// <summary>Afterburner's own next update brings its slot back. Each worker uses
    /// its own generation so a quick off/on cannot silently lose the replacement.</summary>
    private void HideAfterburner(long generation)
    {
        new Thread(() => WithSharedMemory(memory =>
        {
            while (_updates.Current(generation) && RtssSharedMemory.HideAfterburner(memory) is { } delay)
                if (!_updates.Wait(generation, delay)) break;
            return true;
        })) { IsBackground = true, Name = "RTSS Afterburner" }.Start();
    }

    private static bool WriteOverlaySlot(string text) =>
        WithSharedMemory(memory => RtssSharedMemory.Write(memory, text));

    private static bool ClearOverlaySlot()
    {
        var busy = false;
        WithSharedMemory(memory => RtssSharedMemory.Write(memory, null, out busy));
        // No mapping (e.g. RTSS is closed) means there is nothing to retry.
        return !busy;
    }

    private delegate bool AccessMemory(Span<byte> memory);

    private static unsafe bool WithSharedMemory(AccessMemory action)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.ReadWrite);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.ReadWrite);
            if (view.Capacity is <= 0 or > int.MaxValue) return false;
            byte* mem = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref mem);
            try
            {
                return action(new Span<byte>(mem + view.PointerOffset, (int)view.Capacity));
            }
            finally
            {
                view.SafeMemoryMappedViewHandle.ReleasePointer();
            }
        }
        catch (FileNotFoundException)
        {
            return false;   // RTSS isn't running: nothing on screen to show or clear
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: não foi possível atualizar o contador de FPS: {ex.Message}");
            return false;
        }
    }
}
