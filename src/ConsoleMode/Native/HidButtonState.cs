using System.Runtime.InteropServices;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>Native USAGE_AND_PAGE order.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UsageAndPage
{
    public ushort Usage;
    public ushort UsagePage;
}

/// <summary>The reader copies the last valid report under its lock.
/// Only diagnostics need an independent snapshot.</summary>
internal sealed class HidButtonState
{
    public const int Capacity = 64;
    private readonly UsageAndPage[] _held = new UsageAndPage[Capacity];
    private int _count;
    public bool Home { get; private set; }

    public bool Update(UsageAndPage[] report, uint count)
    {
        if (count > Capacity || count > report.Length) return false;
        _count = (int)count;
        report.AsSpan(0, _count).CopyTo(_held);
        Home = false;
        for (var i = 0; i < _count; i++)
        {
            if (!ControllerMapping.IsHomeUsage(_held[i].UsagePage, _held[i].Usage)) continue;
            Home = true;
            break;
        }
        return true;
    }

    public void Clear()
    {
        Home = false;
        _count = 0;
    }

    public IReadOnlyList<(ushort Page, ushort Id)> Snapshot()
    {
        if (_count == 0) return [];
        var snapshot = new (ushort, ushort)[_count];
        for (var i = 0; i < _count; i++) snapshot[i] = (_held[i].UsagePage, _held[i].Usage);
        return snapshot;
    }
}
