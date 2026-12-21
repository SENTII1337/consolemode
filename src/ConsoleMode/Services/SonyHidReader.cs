using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>
/// Reads DS4/DualSense buttons straight from HID so the session chords work while a game has
/// focus. XInput never sees a Sony pad without Steam Input or DS4Windows, and
/// Windows.Gaming.Input only delivers input to the foreground window. Opened shared, so Steam
/// and the game keep reading the pad too.
/// </summary>
public static class SonyHidReader
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, ushort> Buttons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (byte LeftX, byte LeftY, byte RightX, byte RightY)> Sticks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, BatteryReading> Batteries = new(StringComparer.OrdinalIgnoreCase);
    internal readonly record struct Report(byte Id, int Bytes, int Descriptor, ushort Buttons, bool Valid);
    private static readonly Dictionary<string, Report> Reports = new(StringComparer.OrdinalIgnoreCase);
    internal static KeyValuePair<string, Report>[] ReadReports()
    {
        lock (Gate) return Reports.ToArray();
    }

    private static CancellationTokenSource? _cts;
    private static int _users;
    private static int _connection;

    /// <summary>XInput-style bits held on any Sony pad (see ControllerMapping.SonyButtons).</summary>
    public static ushort Held
        => ReadNavigation(null).Buttons;

    internal static (ushort Buttons, int Connection) ReadNavigation(ShortcutNavigation? navigation)
    {
        lock (Gate)
        {
            ushort bits = 0;
            foreach (var b in Buttons.Values)
            {
                navigation?.Observe(b);
                bits |= b;
            }
            return (bits, _connection);
        }
    }

    /// <summary>Copy each connected Sony HID pad's state without combining different devices.</summary>
    public static IReadOnlyDictionary<string, ushort> ReadStates()
    {
        lock (Gate) return new Dictionary<string, ushort>(Buttons, StringComparer.OrdinalIgnoreCase);
    }

    internal static void AddShortcutStates(ShortcutHolds sample)
    {
        lock (Gate) sample.AddHid(Buttons);
    }

    internal static void AddMouseSamples(List<ControllerPointerSample> samples)
    {
        lock (Gate)
        {
            foreach (var (source, stick) in Sticks)
                samples.Add(new ControllerPointerSample(source,
                    ControllerMouseMath.FromHidByte(stick.LeftX, false), ControllerMouseMath.FromHidByte(stick.LeftY, true),
                    ControllerMouseMath.FromHidByte(stick.RightX, false), ControllerMouseMath.FromHidByte(stick.RightY, true),
                    Buttons.TryGetValue(source, out var held) && (held & 0x1000) != 0));
        }
    }

    /// <summary>Mouse sample under one lock, without copying the per-device collections.</summary>
    public static (double LeftX, double LeftY, double RightX, double RightY, bool A) ReadMouseSample()
    {
        lock (Gate)
        {
            double lx = 0, ly = 0, rx = 0, ry = 0;
            foreach (var stick in Sticks.Values)
            {
                Take(ControllerMouseMath.FromHidByte(stick.LeftX, false), ControllerMouseMath.FromHidByte(stick.LeftY, true), ref lx, ref ly);
                Take(ControllerMouseMath.FromHidByte(stick.RightX, false), ControllerMouseMath.FromHidByte(stick.RightY, true), ref rx, ref ry);
            }
            return (lx, ly, rx, ry, ControllerShortcuts.IsHeldOnAnyDevice(0x1000, Buttons));
        }

        static void Take(double x, double y, ref double bestX, ref double bestY)
        {
            if (x * x + y * y > bestX * bestX + bestY * bestY) { bestX = x; bestY = y; }
        }
    }

    /// <summary>Both sticks of each Sony pad as raw bytes (see ControllerMapping.SonySticks), for ControllerMouse.</summary>
    public static IReadOnlyList<(byte LeftX, byte LeftY, byte RightX, byte RightY)> ReadSticks()
    {
        lock (Gate) return [.. Sticks.Values];
    }

    /// <summary>Battery of each Sony pad being read (refreshed every few seconds), for ControllerBatteryMonitor.</summary>
    public static IReadOnlyList<BatteryReading> ReadBatteries()
    {
        lock (Gate) return [.. Batteries.Values];
    }

    public static void Acquire()
    {
        lock (Gate)
        {
            if (_users++ > 0) return;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _ = Task.Run(() => ScanLoopAsync(token));
        }
    }

    public static void Release()
    {
        lock (Gate)
        {
            if (_users == 0 || --_users > 0) return;
            _cts?.Cancel();
            _cts = null;
            Buttons.Clear();
            Reports.Clear();
            Sticks.Clear();
            Batteries.Clear();
        }
    }

    /// <summary>Picks up pads as they connect; each open pad gets its own read loop.</summary>
    private static async Task ScanLoopAsync(CancellationToken ct)
    {
        var reading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                foreach (var info in HidDevices.Inventory.Read())
                {
                    if (ct.IsCancellationRequested) return;
                    if (!info.IsGameController || info.VendorId != ControllerMapping.SonyVendorId) continue;
                    var path = info.Path;
                    lock (reading) { if (reading.Contains(path)) continue; }
                    if (HidDevices.OpenForRead(info) is not { } reader) continue;
                    var pad = new Pad(reader, ControllerMapping.IsDualSense(info.ProductId), info.InputReportLength);
                    lock (reading) { reading.Add(path); }
                    AppLog.Write($"Controle: lendo PlayStation via HID para os atalhos ({(pad.DualSense ? "DualSense" : "DualShock 4")})");
                    _ = Task.Run(async () =>
                    {
                        try { await ReadLoopAsync(path, pad, ct); }
                        catch (Exception ex) { AppLog.Write($"Controle: leitura do PlayStation: {ex.Message}"); }
                        finally
                        {
                            // An earlier watch may finish after a new one opened the same path.
                            lock (Gate)
                            {
                                if (!ct.IsCancellationRequested)
                                {
                                    if (Buttons.Remove(path)) _connection++;
                                    Reports.Remove(path);
                                    Sticks.Remove(path);
                                    Batteries.Remove(path);
                                }
                            }
                            lock (reading) { reading.Remove(path); }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"Controle: HID: {ex.Message}");
            }
            try { await Task.Delay(3000, ct); } catch (OperationCanceledException) { break; }
        }
    }

    private sealed record Pad(HidReader Reader, bool DualSense, int ReportLength);

    private static async Task ReadLoopAsync(string path, Pad pad, CancellationToken ct)
    {
        try
        {
            await using var stream = new FileStream(pad.Reader.Handle, FileAccess.Read, 0, isAsync: true);
            var buffer = new byte[Math.Max(pad.ReportLength, 64)];
            var loggedFirst = false;
            var loggedUnknown = false;
            var state = new SonyReportState();
            Report? previous = null;
            long nextBattery = 0;
            while (!ct.IsCancellationRequested)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, pad.ReportLength), ct);
                if (read <= 0) break;
                // Once per pad, so a pad that reads wrong can be diagnosed from the log alone.
                if (!loggedFirst)
                {
                    loggedFirst = true;
                    AppLog.Write($"Controle: HID {(pad.DualSense ? "DualSense" : "DualShock 4")}: relatório 0x{buffer[0]:X2} com {read} bytes (descritor declara {pad.ReportLength})");
                }
                if (!loggedUnknown && !ControllerMapping.IsKnownSonyReport(buffer[0]))
                {
                    loggedUnknown = true;
                    AppLog.Write($"Controle: HID: relatório 0x{buffer[0]:X2} não reconhecido; os botões desse formato não são lidos");
                }
                var bits = ControllerMapping.SonyButtons(buffer.AsSpan(0, read), pad.DualSense, pad.ReportLength);
                var sticks = ControllerMapping.SonySticks(buffer.AsSpan(0, read), pad.DualSense, pad.ReportLength);
                // The battery barely moves: parse it every few seconds, not on every report.
                var now = Environment.TickCount64;
                var battery = now >= nextBattery ? ControllerBattery.FromSonyReport(buffer.AsSpan(0, read), pad.DualSense, pad.ReportLength) : null;
                if (now >= nextBattery) nextBattery = now + 5000;
                var changed = state.Update(bits, sticks);
                var report = new Report(buffer[0], read, pad.ReportLength, (ushort)(bits & ControllerShortcuts.Allowed),
                    ControllerMapping.HasButtonBytes(buffer.AsSpan(0, read), pad.DualSense, pad.ReportLength));
                var reportChanged = previous != report;
                if (!changed.Buttons && !changed.Sticks && battery is null && !reportChanged) continue;
                previous = report;
                if (reportChanged && ShortcutDiagnostics.Enabled)
                    ShortcutDiagnostics.Record("Sony", path, bits, $"relatório=0x{report.Id:X2}, bytes={read}/{pad.ReportLength}, " +
                        (report.Valid ? "decodificado" : "ignorado: curto ou desconhecido"));
                lock (Gate)
                {
                    if (ct.IsCancellationRequested) return;
                    if (reportChanged) Reports[path] = report;
                    if (changed.Buttons)
                    {
                        if (!Buttons.ContainsKey(path)) _connection++;
                        Buttons[path] = bits;
                    }
                    if (changed.Sticks && sticks is { } s) Sticks[path] = s;
                    if (battery is { } b)
                        Batteries[path] = new BatteryReading(path, pad.DualSense ? "DualSense" : "DualShock 4", b.Percent, b.Charging, false, ControllerBattery.SourceSony);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // Unplugged, or the watch stopped: the scan loop reopens the pad if it comes back.
        }
        finally
        {
            pad.Reader.Dispose();
        }
    }
}
