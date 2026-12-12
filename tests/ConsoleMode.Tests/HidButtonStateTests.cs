using System.Runtime.InteropServices;
using ConsoleMode.Native;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public sealed class HidButtonStateTests
{
    private static readonly UsageAndPage Button = new() { Usage = 8, UsagePage = 9 };
    private static readonly UsageAndPage Guide = new() { Usage = 0x85, UsagePage = 1 };

    [Fact]
    public void The_native_buffer_uses_id_before_page_and_diagnostics_use_page_before_id()
    {
        Assert.Equal(4, Marshal.SizeOf<UsageAndPage>());
        var input = MemoryMarshal.Cast<ushort, UsageAndPage>(new ushort[] { 0x0223, 0x0C }).ToArray();
        var state = new HidButtonState();
        Assert.True(state.Update(input, 1));
        Assert.True(state.Home);
        var usage = Assert.Single(state.Snapshot());
        Assert.Equal(0x0C, usage.Page);
        Assert.Equal(0x0223, usage.Id);
    }

    [Fact]
    public void A_shorter_read_does_not_repeat_buttons_from_the_previous_report()
    {
        var input = new[] { Button, Guide };
        var state = new HidButtonState();
        Assert.True(state.Update(input, 2));
        Assert.True(state.Home);
        var old = state.Snapshot();
        Assert.True(state.Update(input, 1));
        Assert.False(state.Home);
        Assert.Single(state.Snapshot());
        Assert.Equal(2, old.Count);
        Assert.True(state.Update(input, 0));
        Assert.Empty(state.Snapshot());
    }

    [Fact]
    public void Reader_reuse_and_bad_counts_cannot_change_the_last_report()
    {
        var input = new[] { Guide };
        var state = new HidButtonState();
        state.Update(input, 1);
        input[0] = Button;
        Assert.False(state.Update(input, 2));
        Assert.False(state.Update(new UsageAndPage[65], 65));
        Assert.False(state.Update(input, uint.MaxValue));
        Assert.True(state.Home);
        Assert.Equal(0x85, Assert.Single(state.Snapshot()).Id);
        state.Clear();
        Assert.False(state.Home);
        Assert.Empty(state.Snapshot());
    }

    [Fact]
    public void A_high_report_rate_does_not_allocate_snapshots()
    {
        var state = new HidButtonState();
        var input = new[] { Button, Guide };
        for (var i = 0; i < 10; i++) state.Update(input, 2);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) state.Update(input, (uint)(i % 3));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }
}
