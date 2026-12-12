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

    public bool IsRunning()
    {
        foreach (var name in new[] { "RTSS", "RTSSHooksLoader64", "RTSSHooksLoader" })
        {
            if (Process.GetProcessesByName(name).Length > 0) return true;
        }
        return false;
    }

    public bool EnsureRunning()
    {
        if (IsRunning()) return true;
        var exe = GetInstallPath();
        if (exe is null) return false;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = exe, WindowStyle = ProcessWindowStyle.Hidden, UseShellExecute = true });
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
            using var monitor = new HardwareMonitor();
            while (Volatile.Read(ref _overlayGeneration) == generation)
            {
                Thread.Sleep(1000);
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
        _afterburnerHider = new Thread(HideAfterburnerLoop) { IsBackground = true, Name = "RTSS Afterburner", Priority = ThreadPriority.AboveNormal };
        _afterburnerHider.Start();
    }

    /// <summary>
    /// RTSS draws every slot and has no way to hide one, and Afterburner's own OSD hotkey turns off
    /// the whole OSD (ours too). So, while our counter is on, empty Afterburner's slot text right
    /// after each rewrite (it does one per polling period, ~1 s): at worst it shows for a frame.
    /// Once we stop, its next rewrite brings it back by itself.
    /// </summary>
    private unsafe void HideAfterburnerLoop()
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.ReadWrite);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.ReadWrite);
            byte* mem = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref mem);
            try
            {
                mem += view.PointerOffset;
                var afterburner = System.Text.Encoding.ASCII.GetBytes(AfterburnerOwner);
                var version = *(uint*)(mem + OffVersion);
                var entrySize = *(uint*)(mem + OffOsdEntrySize);
                var slot = mem + *(uint*)(mem + OffOsdArrOffset);   // Afterburner keeps slot 0
                var hasEx2 = version >= 0x00020014 && entrySize > EntryOsdEx2;
                while (_hideAfterburner && *(uint*)mem == Signature)
                {
                    if (IsOwner(slot, afterburner) && (slot[EntryOsd] != 0 || slot[EntryOsdEx] != 0 || (hasEx2 && slot[EntryOsdEx2] != 0)))
                    {
                        slot[EntryOsd] = 0;
                        slot[EntryOsdEx] = 0;
                        if (hasEx2) slot[EntryOsdEx2] = 0;
                        Interlocked.Increment(ref *(int*)(mem + OffOsdFrame));
                    }
                    Thread.Sleep(1);
                }
            }
            finally
            {
                view.SafeMemoryMappedViewHandle.ReleasePointer();
            }
        }
        catch (FileNotFoundException)
        {
            // RTSS closed: nothing to hide
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: não foi possível esconder o OSD do Afterburner: {ex.Message}");
        }
    }

    // RTSSSharedMemoryV2 (RTSS SDK, RTSSSharedMemory.h): header offsets and OSD entry layout.
    private const uint Signature = 0x52545353;   // 'RTSS'
    private const int OffVersion = 4, OffOsdEntrySize = 20, OffOsdArrOffset = 24, OffOsdArrSize = 28, OffOsdFrame = 32, OffBusy = 36;
    private const int EntryOsd = 0, EntryOwner = 256, EntryOsdEx = 512, OsdSize = 256, OwnerSize = 256, OsdExSize = 4096;
    private const int EntryOsdEx2 = EntryOsdEx + OsdExSize + 262144;   // after szOSDEx and the 256 KB object buffer
    private const string AfterburnerOwner = "MSIAfterburner";

    /// <summary>null = release our slot. Mirrors UpdateOSD/ReleaseOSD from the SDK sample.</summary>
    private static unsafe bool WriteOverlaySlot(string? text)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.ReadWrite);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.ReadWrite);
            byte* mem = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref mem);
            try
            {
                mem += view.PointerOffset;
                var version = *(uint*)(mem + OffVersion);
                if (*(uint*)mem != Signature || version < 0x00020000) return false;

                var entrySize = *(uint*)(mem + OffOsdEntrySize);
                var arrOffset = *(uint*)(mem + OffOsdArrOffset);
                var arrSize = *(uint*)(mem + OffOsdArrSize);
                var owner = System.Text.Encoding.ASCII.GetBytes(RtssOverlay.Owner);
                var entries = mem + arrOffset;

                if (text is null)
                {
                    // Slot 0 belongs to the primary client (Afterburner); third parties start at 1.
                    for (uint i = 1; i < arrSize; i++)
                    {
                        var entry = entries + i * entrySize;
                        if (!IsOwner(entry, owner)) continue;
                        new Span<byte>(entry, (int)entrySize).Clear();
                        Interlocked.Increment(ref *(int*)(mem + OffOsdFrame));
                    }
                    return true;
                }

                // The slot we hold already, else the first free one.
                byte* slot = null;
                for (uint i = 1; i < arrSize && slot is null; i++)
                    if (IsOwner(entries + i * entrySize, owner)) slot = entries + i * entrySize;
                for (uint i = 1; i < arrSize && slot is null; i++)
                {
                    var entry = entries + i * entrySize;
                    if (entry[EntryOwner] != 0) continue;
                    owner.CopyTo(new Span<byte>(entry + EntryOwner, OwnerSize));
                    slot = entry;
                }
                if (slot is null) return false;

                var bytes = System.Text.Encoding.Latin1.GetBytes(text);   // RTSS's font has ° (0xB0)
                var extended = version >= 0x00020007;
                var target = new Span<byte>(slot + (extended ? EntryOsdEx : EntryOsd), extended ? OsdExSize : OsdSize);
                // v2.14+: bit 0 of dwBusy locks the OSD while the renderer reads it.
                var lockable = version >= 0x0002000e;
                ref var busy = ref *(int*)(mem + OffBusy);
                for (var spin = 0; lockable && (Interlocked.Or(ref busy, 1) & 1) != 0; spin++)
                {
                    if (spin > 200) return false;
                    Thread.Sleep(1);
                }
                try
                {
                    target.Clear();
                    bytes.AsSpan(0, Math.Min(bytes.Length, target.Length - 1)).CopyTo(target);
                }
                finally
                {
                    if (lockable) Interlocked.And(ref busy, ~1);
                }
                Interlocked.Increment(ref *(int*)(mem + OffOsdFrame));
                return true;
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

    private static unsafe bool IsOwner(byte* entry, byte[] owner) =>
        new ReadOnlySpan<byte>(entry + EntryOwner, owner.Length + 1).SequenceEqual([.. owner, (byte)0]);
}
