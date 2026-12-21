using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.SignInProbe;

internal sealed class SonyPointerSource : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<string, (ControllerPointerSample Sample, long At)> _samples = new();
    private readonly Dictionary<string, ushort> _buttons = new();
    private readonly Dictionary<string, ushort> _dpad = new();
    private readonly HashSet<string> _reading = new();
    private readonly CancellationTokenSource _stop;
    private readonly Task _scanner;

    internal SonyPointerSource(CancellationToken token)
    {
        _stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        _scanner = Task.Run(() => Scan(_stop.Token));
    }

    internal void CopyTo(List<ControllerPointerSample> samples)
    {
        lock (_gate)
            foreach (var value in _samples.Values)
                if (Environment.TickCount64 - value.At < 1500) samples.Add(value.Sample);
    }

    internal ushort Held(string source) { lock (_gate) return _buttons.GetValueOrDefault(source); }
    internal ushort Dpad(string source) { lock (_gate) return _dpad.GetValueOrDefault(source); }

    private async Task Scan(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                foreach (var info in HidDevices.Inventory.Read())
                {
                    if (!info.IsGameController || info.VendorId != ControllerMapping.SonyVendorId
                        || info.InputReportLength is < 10 or > 512) continue;
                    lock (_gate) { if (!_reading.Add(info.Path)) continue; }
                    _ = Read(info, token);
                }
                await Task.Delay(3000, token);
                HidDevices.Inventory.Invalidate();
            }
        }
        catch (OperationCanceledException) { }
        catch { _stop.Cancel(); }
    }

    private async Task Read(HidInfo info, CancellationToken token)
    {
        try
        {
            using var reader = HidDevices.OpenForRead(info);
            if (reader is null) return;
            await using var stream = new FileStream(reader.Handle, FileAccess.Read, 0, true);
            var buffer = new byte[info.InputReportLength];
            var dualSense = ControllerMapping.IsDualSense(info.ProductId);
            while (!token.IsCancellationRequested)
            {
                var count = await stream.ReadAsync(buffer, token);
                if (count == 0) break;
                if (ControllerMapping.SonySticks(buffer.AsSpan(0, count), dualSense, info.InputReportLength) is not { } sticks) continue;
                var buttons = ControllerMapping.SonyButtons(buffer.AsSpan(0, count), dualSense, info.InputReportLength);
                var dpad = ControllerMapping.SonyDpad(buffer.AsSpan(0, count), dualSense, info.InputReportLength);
                var sample = new ControllerPointerSample(info.Path,
                    ControllerMouseMath.FromHidByte(sticks.LeftX, false), ControllerMouseMath.FromHidByte(sticks.LeftY, true),
                    ControllerMouseMath.FromHidByte(sticks.RightX, false), ControllerMouseMath.FromHidByte(sticks.RightY, true),
                    (buttons & 0x1000) != 0);
                lock (_gate)
                {
                    _samples[info.Path] = (sample, Environment.TickCount64);
                    _buttons[info.Path] = buttons;
                    _dpad[info.Path] = dpad;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch { } // Device removal ends this source without logging any input.
        finally
        {
            lock (_gate) { _samples.Remove(info.Path); _buttons.Remove(info.Path); _dpad.Remove(info.Path); _reading.Remove(info.Path); }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _scanner.Wait(1000); } catch { }
        // Readers own their cancellation tokens until asynchronous I/O has drained.
    }
}
