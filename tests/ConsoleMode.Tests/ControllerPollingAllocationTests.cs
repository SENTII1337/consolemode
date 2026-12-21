using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControllerPollingAllocationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pointer_ownership_reuses_a_warmed_device_list_without_allocations(bool moving)
    {
        var pads = new List<ControllerPointerSample> { new("sony", 0, 0, 0, 0, false), new("xinput", 0, 0, 0, 0, false) };
        var owner = new ControllerPointerOwner();
        owner.Select(pads);
        if (moving) pads[0] = pads[0] with { LeftX = .75 };
        for (var i = 0; i < 1000; i++) owner.Select(pads);
        Assert.Equal(0, SteadyAllocation(() =>
        {
            var found = 0;
            for (var i = 0; i < 10_000; i++) if (owner.Select(pads).Source is not null) found++;
            return found;
        }, moving ? 10_000 : 0));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(16, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(16, true)]
    public void Signin_sampling_has_no_steady_state_allocations_after_capacity_growth(int count, bool moving)
    {
        var pads = Enumerable.Range(0, count).Select(i => new AccessPad(new("pad-" + i, 0, 0, 0, 0, false), false, false)).ToList();
        var gesture = new ControllerAccessGesture();
        gesture.Update(pads);
        if (moving) pads[^1] = pads[^1] with { Pointer = pads[^1].Pointer with { LeftX = .75 } };
        for (var i = 0; i < 1000; i++) gesture.Update(pads);
        Assert.Equal(0, SteadyAllocation(() =>
        {
            var found = 0;
            for (var i = 0; i < 10_000; i++) if (gesture.Update(pads).X > 0) found++;
            return found;
        }, moving ? 10_000 : 0));
    }

    private static long SteadyAllocation(Func<int> run, int expected)
    {
        // A late tiered-JIT/test-host initialization can add a one-off allocation.
        // Per-poll allocations must still fail every window; require a zero-byte steady window.
        var minimum = long.MaxValue;
        for (var sample = 0; sample < 3; sample++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var found = run();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(expected, found);
            minimum = Math.Min(minimum, allocated);
        }
        return minimum;
    }
}
