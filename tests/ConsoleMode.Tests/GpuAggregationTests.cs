using ConsoleMode.Services;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public sealed class GpuAggregationTests
{
    private const string First = "luid_0xFFFFFFFE_0x1234ABCD_phys_0";
    private const string Second = "luid_0xFFFFFFFE_0x1234ABCD_phys_1";
    private const string Engine = First + "_eng_3_engtype_3D";

    [Fact]
    public void Same_adapter_with_a_different_physical_index_stays_separate()
    {
        var data = new GpuCounters.Accumulator();
        data.AddEngine("pid_12_" + Engine, 25);
        data.AddEngine("pid_34_" + Engine.ToUpperInvariant(), 35);
        data.AddEngine(Second + "_eng_3_engtype_3D", 55);
        data.AddMemory(First, 1024 * 1024);
        data.AddMemory(Second, 3 * 1024 * 1024);
        var selected = data.Busiest()!.Value;
        Assert.Equal(60, selected.Usage);
        Assert.Equal(First, selected.Key, ignoreCase: true);
        Assert.Equal(-2, selected.LuidHigh);
        Assert.Equal(0x1234abcdu, selected.LuidLow);
        Assert.Equal(1d, data.DedicatedMb(selected.Key));
        Assert.Equal(3d, data.DedicatedMb(Second));
        data.Clear();
        Assert.Null(data.Busiest());
        Assert.Null(data.DedicatedMb(selected.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pid_3_luid_0x")]
    [InlineData("luid_0x00000000_0xFFFFFFFF_phys_4294967296_eng_0_engtype_3D")]
    [InlineData("luid_0x12345678_0xABCXYZFA_phys_0_eng_0_engtype_3D")]
    [InlineData(First + "_eng_4294967296_engtype_3D")]
    [InlineData(First + "_eng_-1_engtype_3D")]
    [InlineData(First + "_eng_1_engtype_")]
    public void Invalid_and_overflowing_instances_cannot_end_sampling(string name)
    {
        Assert.Null(GpuCounters.Busiest([(name, 100)]));
        Assert.Equal(10, GpuCounters.Busiest([(name, 100), (Engine, 10)])!.Value.Usage);
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    [InlineData(-5)]
    public void Invalid_samples_do_not_poison_a_valid_engine(double value)
    {
        Assert.Equal(5, GpuCounters.Busiest([(Engine, value), (Engine, 5)])!.Value.Usage);
        Assert.Null(GpuCounters.DedicatedMb([(First, value)], First));
    }

    [Fact]
    public void Clock_uses_the_busiest_available_engine_if_there_is_no_3d_node()
    {
        var adapter = GpuCounters.Busiest([(First + "_eng_0_engtype_Copy", 30), (First + "_eng_8_engtype_Compute", 80)]);
        Assert.Equal(8u, adapter!.Value.Node);
        Assert.Equal(80, adapter.Value.Usage);
    }

    [Fact]
    public void A_reused_accumulator_does_not_allocate_per_engine_name()
    {
        var data = new GpuCounters.Accumulator();
        // Warm both insertion and comparison of existing value-tuple keys.
        for (var i = 0; i < 10; i++)
        {
            data.AddEngine(Engine, 1);
            data.AddMemory(First, 4);
        }
        data.Clear();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++)
        {
            data.AddEngine(Engine, 0.001);
            data.AddMemory(First, 4);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Equal(10, data.Busiest()!.Value.Usage, 5);
    }
}
