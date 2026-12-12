using System.Runtime.InteropServices;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>
/// Windows performance counters (PDH), the same source Task Manager reads. Counter paths are the
/// English names (PdhAddEnglishCounter), so they work on a Windows in any language.
/// </summary>
public sealed class PerfCounters : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhFmtNoCap100 = 0x00008000;
    private const int PdhMoreData = unchecked((int)0x800007D2);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhOpenQueryW(string? dataSource, nint userData, out nint query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhAddEnglishCounterW(nint query, string path, nint userData, out nint counter);

    [DllImport("pdh.dll")]
    private static extern int PdhCollectQueryData(nint query);

    [DllImport("pdh.dll")]
    private static extern int PdhGetFormattedCounterValue(nint counter, uint format, out uint type, out PerformanceCounterBuffer.FormattedValue value);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint bufferSize, out uint itemCount, nint buffer);

    [DllImport("pdh.dll")]
    private static extern int PdhCloseQuery(nint query);

    private nint _query;
    private byte[] _buffer = [];

    public PerfCounters()
    {
        if (PdhOpenQueryW(null, 0, out _query) != 0) _query = 0;
    }

    /// <summary>0 when the counter doesn't exist on this machine (old Windows, no GPU driver…).</summary>
    public nint Add(string path) =>
        _query != 0 && PdhAddEnglishCounterW(_query, path, 0, out var counter) == 0 ? counter : 0;

    /// <summary>Takes a sample; rates (usage %) need two, so the first read after this returns null.</summary>
    public void Collect()
    {
        if (_query != 0) PdhCollectQueryData(_query);
    }

    public double? Read(nint counter)
    {
        if (counter == 0) return null;
        return PdhGetFormattedCounterValue(counter, PdhFmtDouble | PdhFmtNoCap100, out _, out var value) == 0 && value.Valid
            ? value.Value : null;
    }

    /// <summary>The visitor consumes names while the query buffer is pinned. Reuse its capacity
    /// between samples. If the set grew, ask PDH for a fresh required size before retrying.</summary>
    internal unsafe void ReadAll(nint counter, PerformanceCounterBuffer.Visitor visit)
    {
        if (counter == 0 || _query == 0) return;
        const uint format = PdhFmtDouble | PdhFmtNoCap100;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            uint size = 0;
            if (PdhGetFormattedCounterArrayW(counter, format, ref size, out _, 0) != PdhMoreData
                || size is 0 or > PerformanceCounterBuffer.MaximumSize) return;
            if (_buffer.Length < size)
                _buffer = new byte[Math.Min(PerformanceCounterBuffer.MaximumSize, (int)size + 4096)];
            size = (uint)_buffer.Length;
            fixed (byte* ptr = _buffer)
            {
                var result = PdhGetFormattedCounterArrayW(counter, format, ref size, out var count, (nint)ptr);
                if (result == PdhMoreData) continue;
                if (result == 0 && size <= _buffer.Length)
                    PerformanceCounterBuffer.Visit(_buffer.AsSpan(0, (int)size), (nuint)ptr, count, visit);
                return;
            }
        }
    }

    public void Dispose()
    {
        _buffer = [];
        if (_query == 0) return;
        PdhCloseQuery(_query);
        _query = 0;
    }
}
