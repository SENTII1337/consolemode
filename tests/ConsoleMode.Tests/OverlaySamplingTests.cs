using ConsoleMode.Services;
using static ConsoleMode.Services.RtssOverlay;

namespace ConsoleMode.Tests;

public sealed class OverlaySamplingTests
{
    [Theory]
    [InlineData(External)]
    [InlineData(Off)]
    [InlineData(FpsOnly)]
    [InlineData(null)]
    [InlineData("unknown")]
    public void Styles_without_statistics_ignore_saved_custom_fields(string? style)
    {
        var plan = SamplingFor(style, new FpsOverlayLayout { ShowCpu = true, ShowGpuTemp = true, ShowRam = true });
        Assert.Equal(Item.None, plan.Fields);
        Assert.False(plan.Counters);
        Assert.False(plan.Driver);
    }

    [Fact]
    public void Compact_does_not_query_gpu_driver_or_clocks()
    {
        var plan = SamplingFor(Compact);
        Assert.True(plan.Counters && plan.Cpu && plan.Gpu && plan.Ram && plan.Engines);
        Assert.False(plan.Driver || plan.Dedicated || plan.CpuClock || plan.GpuClock || plan.GpuTemp || plan.Vram);
    }

    [Fact]
    public void Detailed_requests_every_available_statistic()
    {
        var plan = SamplingFor(Detailed);
        Assert.True(plan.Counters && plan.Cpu && plan.CpuClock && plan.Ram);
        Assert.True(plan.Engines && plan.Driver && plan.Dedicated && plan.Vram && plan.Gpu && plan.GpuClock && plan.GpuTemp);
    }

    [Fact]
    public void Every_custom_combination_queries_only_its_dependencies()
    {
        for (var mask = 0; mask < 128; mask++)
        {
            var layout = new FpsOverlayLayout
            {
                ShowRam = (mask & 1) != 0,
                ShowCpu = (mask & 2) != 0,
                ShowCpuClock = (mask & 4) != 0,
                ShowGpu = (mask & 8) != 0,
                ShowGpuClock = (mask & 16) != 0,
                ShowGpuTemp = (mask & 32) != 0,
                ShowVram = (mask & 64) != 0
            };
            var plan = SamplingFor(Custom, layout);
            Assert.Equal(mask != 0, NeedsHardware(Custom, layout));
            Assert.Equal(mask >= 2, plan.Counters);
            Assert.Equal(mask >= 8, plan.Engines);
            Assert.Equal(mask >= 16, plan.Driver);
            Assert.Equal(plan.Driver, plan.Dedicated);
            Assert.Equal(layout.ShowRam, plan.Ram);
            Assert.Equal(layout.ShowCpu, plan.Cpu);
            Assert.Equal(layout.ShowCpuClock, plan.CpuClock);
            Assert.Equal(layout.ShowGpu, plan.Gpu);
            Assert.Equal(layout.ShowGpuClock, plan.GpuClock);
            Assert.Equal(layout.ShowGpuTemp, plan.GpuTemp);
            Assert.Equal(layout.ShowVram, plan.Vram);
        }
    }
}
