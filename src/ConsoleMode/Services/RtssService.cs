using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

public sealed class RtssService
{
    private static readonly string[] InstallCandidates =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RivaTuner Statistics Server", "RTSS.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RivaTuner Statistics Server", "RTSS.exe")
    ];

    public bool IsInstalled => !string.IsNullOrWhiteSpace(GetInstallPath());
    public bool IsReady => IsInstalled && AppPaths.HasRtssCli;

    public string? GetInstallPath() => InstallCandidates.FirstOrDefault(File.Exists);

    public bool IsRunning() => ProcessCatalog.IsRunning("RTSS") ||
        ProcessCatalog.IsRunning("RTSSHooksLoader64") || ProcessCatalog.IsRunning("RTSSHooksLoader");

    public bool EnsureRunning()
    {
        if (IsRunning()) return true;
        var exe = GetInstallPath();
        if (exe is null) return false;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = exe, WindowStyle = ProcessWindowStyle.Hidden, UseShellExecute = true })?.Dispose();
            Thread.Sleep(1500);
            return IsRunning();
        }
        catch
        {
            return false;
        }
    }

    private RtssLimitSession? _limits;
    private RtssLimitSession Limits => _limits ??= new RtssLimitSession(AppPaths.BackupRtssFpsFile,
        () => IsReady && EnsureRunning(), args => ProcessRunner.RunCapture(AppPaths.RtssCliPath, args));

    public bool RestorePending => Limits.RestorePending;

    public OperationResult SetLimit(int fpsLimit, ConsoleRuntimeState state)
    {
        try
        {
            Limits.SetLimit(fpsLimit, state);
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

    /// <summary>
    /// Shows our FPS counter (RtssOverlay.Text) in our own OSD slot, or clears that slot when
    /// the text is empty. With <paramref name="hideOthers"/>, MSI Afterburner's OSD is kept hidden
    /// meanwhile (see HideAfterburnerLoop): an empty text then means nothing on screen at all.
    /// </summary>
    public bool SetOverlay(string text, bool hideOthers)
    {
        StopTicker();
        return ShowOverlay(text, hideOthers);
    }

    /// <summary>
    /// Applies a style from <see cref="RtssOverlay"/>. Styles with CPU/GPU/memory are rewritten every
    /// second from a <see cref="HardwareMonitor"/> until the next SetOverlay/ApplyOverlay.
    /// </summary>
    public bool ApplyOverlay(string? style, FpsOverlayLayout? layout)
    {
        var generation = StopTicker();
        var text = RtssOverlay.Text(style, layout);
        if (!ShowOverlay(text, RtssOverlay.HidesOthers(style))) return false;
        if (text.Length > 0 && RtssOverlay.NeedsHardware(style, layout))
            new Thread(() => TickOverlay(generation, style, layout)) { IsBackground = true, Name = "RTSS counter" }.Start();
        return true;
    }

    private readonly object _slotLock = new();
    private int _overlayGeneration;

    /// <summary>Ends the running ticker (its next write sees a newer generation) and returns the new generation.</summary>
    private int StopTicker()
    {
        lock (_slotLock) return ++_overlayGeneration;
    }

    private void TickOverlay(int generation, string? style, FpsOverlayLayout? layout)
    {
        try
        {
            using var monitor = new HardwareMonitor(style, layout);
            while (Volatile.Read(ref _overlayGeneration) == generation)
            {
                Thread.Sleep(1000);
                if (Volatile.Read(ref _overlayGeneration) != generation) return;
                var text = RtssOverlay.Text(style, layout, monitor.Sample());
                // Checked under the lock so a session that just ended can't get the counter back.
                lock (_slotLock)
                {
                    if (_overlayGeneration != generation) return;
                    WriteOverlaySlot(text);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: o contador parou de atualizar CPU/GPU: {ex.Message}");
        }
    }

    private bool ShowOverlay(string text, bool hideOthers)
    {
        if (string.IsNullOrEmpty(text))
        {
            WriteOverlaySlot(null);
            // Off doesn't start RTSS just to hide something that isn't there.
            if (hideOthers && IsRunning()) HideAfterburner();
            else _hideAfterburner = false;
            return true;
        }
        if (!EnsureRunning()) return false;
        // Right after RTSS starts its shared memory may not be there yet.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (WriteOverlaySlot(text))
            {
                if (hideOthers) HideAfterburner();
                else _hideAfterburner = false;
                return true;
            }
            Thread.Sleep(300);
        }
        return false;
    }

    private volatile bool _hideAfterburner;
    private Thread? _afterburnerHider;

    private void HideAfterburner()
    {
        _hideAfterburner = true;
        if (_afterburnerHider is { IsAlive: true }) return;
        _afterburnerHider = new Thread(HideAfterburnerLoop) { IsBackground = true, Name = "RTSS Afterburner" };
        _afterburnerHider.Start();
    }

    /// <summary>Afterburner rewrites its slot periodically. Once we stop hiding it,
    /// its own next update brings it back without changing its OSD settings.</summary>
    private void HideAfterburnerLoop() => WithSharedMemory(memory =>
    {
        while (_hideAfterburner && RtssSharedMemory.HideAfterburner(memory) is { } delay)
            Thread.Sleep(delay);
        return true;
    });

    private static bool WriteOverlaySlot(string? text) =>
        WithSharedMemory(memory => RtssSharedMemory.Write(memory, text));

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
