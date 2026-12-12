using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>
/// CPU, GPU and memory for the FPS counter (RtssOverlay), from Windows' own counters and the display
/// driver: nothing to install and no admin. Sample() is meant to be called about once a second;
/// usages need two samples, so the first one has them empty.
/// </summary>
public sealed class HardwareMonitor : IDisposable
{
    private readonly RtssOverlay.SamplingPlan _plan;
    private readonly PerfCounters? _pdh;
    private readonly GpuCounters.Accumulator? _gpu;
    private readonly PerformanceCounterBuffer.Visitor? _addEngine, _addMemory;
    private readonly nint _cpuUsage, _cpuPerformance, _cpuFrequency, _gpuEngines, _gpuDedicated;

    public HardwareMonitor(string? style = RtssOverlay.Detailed, FpsOverlayLayout? layout = null)
    {
        _plan = RtssOverlay.SamplingFor(style, layout);
        if (!_plan.Counters) return;
        _pdh = new PerfCounters();
        try
        {
            if (_plan.Cpu)
            {
                _cpuUsage = _pdh.Add(@"\Processor Information(_Total)\% Processor Utility");
                if (_cpuUsage == 0) _cpuUsage = _pdh.Add(@"\Processor Information(_Total)\% Processor Time");
            }
            if (_plan.CpuClock)
            {
                _cpuPerformance = _pdh.Add(@"\Processor Information(_Total)\% Processor Performance");
                _cpuFrequency = _pdh.Add(@"\Processor Information(_Total)\Processor Frequency");
            }
            if (_plan.Engines)
            {
                _gpu = new GpuCounters.Accumulator();
                _addEngine = _gpu.AddEngine;
                _gpuEngines = _pdh.Add(@"\GPU Engine(*)\Utilization Percentage");
                if (_plan.Dedicated)
                {
                    _addMemory = _gpu.AddMemory;
                    _gpuDedicated = _pdh.Add(@"\GPU Adapter Memory(*)\Dedicated Usage");
                }
            }
            _pdh.Collect();
        }
        catch
        {
            _pdh.Dispose();
            throw;
        }
    }

    public HardwareSample Sample()
    {
        _pdh?.Collect();
        var frequency = _pdh?.Read(_cpuFrequency);
        var performance = _pdh?.Read(_cpuPerformance);
        if (_gpu is not null)
        {
            _gpu.Clear();
            _pdh!.ReadAll(_gpuEngines, _addEngine!);
            if (_addMemory is not null) _pdh.ReadAll(_gpuDedicated, _addMemory);
        }
        var gpu = _gpu?.Busiest();
        var kmt = _plan.Driver && gpu is { } a
            ? GpuKmt.Read(a.LuidLow, a.LuidHigh, a.Node, _plan.GpuTemp, _plan.GpuClock, _plan.Vram)
            : default;
        var (ramUsed, ramTotal) = _plan.Ram ? SystemMemory.Read() : default;

        return new HardwareSample
        {
            CpuUsage = _pdh?.Read(_cpuUsage) is { } cpu ? Math.Clamp(cpu, 0, 100) : null,
            CpuClockMhz = frequency is > 0 && performance is > 0 ? frequency * performance / 100 : null,
            GpuUsage = _plan.Gpu ? gpu?.Usage : null,
            GpuClockMhz = kmt.ClockMhz,
            GpuTempC = kmt.TemperatureC,
            VramUsedMb = _plan.Vram && gpu is { } g ? _gpu!.DedicatedMb(g.Key) : null,
            VramTotalMb = kmt.DedicatedMb,
            RamUsedMb = ramUsed,
            RamTotalMb = ramTotal
        };
    }

    public void Dispose() => _pdh?.Dispose();
}
