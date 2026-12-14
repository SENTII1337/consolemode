using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControllerMouseSamplerTests
{
    [Fact]
    public void Pausing_between_reads_rejects_the_in_flight_sample_and_releases_a_drag_once()
    {
        var sampler = new ControllerMouseSampler(false);
        var gesture = new ClickGesture();
        Assert.Equal(MouseStep.Reset, sampler.Next(TimeSpan.Zero));
        Assert.Equal(MouseStep.Sample, sampler.Next(TimeSpan.Zero));
        gesture.Update(false, TimeSpan.Zero);
        gesture.Update(true, TimeSpan.FromMilliseconds(20));
        Assert.Equal(ClickEvent.LeftDown, gesture.Update(true, TimeSpan.FromSeconds(1)));
        sampler.Pause(true);
        sampler.Pause(false);
        Assert.False(sampler.CanApplySample);
        Assert.Equal(MouseStep.Reset, sampler.Next(TimeSpan.Zero));
        Assert.True(gesture.Reset());
        Assert.Equal(MouseStep.Sample, sampler.Next(TimeSpan.Zero));
        Assert.True(sampler.CanApplySample);
        Assert.Equal(ClickEvent.None, gesture.Update(true, TimeSpan.FromSeconds(10)));
        Assert.Equal(ClickEvent.None, gesture.Update(false, TimeSpan.FromSeconds(11)));
        Assert.False(gesture.Reset());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_paused_mouse_never_polls_and_wakes_on_resume_or_stop(bool stop)
    {
        var sampler = new ControllerMouseSampler(true);
        Assert.Equal(MouseStep.Reset, sampler.Next(TimeSpan.Zero));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = Task.Run(() =>
        {
            started.SetResult();
            return sampler.Next(TimeSpan.Zero);
        });
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(sampler.CanApplySample);
            Assert.False(worker.IsCompleted);
            if (stop) sampler.Stop();
            else sampler.Pause(false);
            Assert.Equal(stop ? MouseStep.Stop : MouseStep.Reset, await worker.WaitAsync(TimeSpan.FromSeconds(5)));
            if (!stop) Assert.Equal(MouseStep.Sample, sampler.Next(TimeSpan.Zero));
        }
        finally { sampler.Stop(); }
    }

    [Fact]
    public async Task Stop_interrupts_the_timer_and_cannot_restart_a_retired_worker()
    {
        var sampler = new ControllerMouseSampler(false);
        Assert.Equal(MouseStep.Reset, sampler.Next(TimeSpan.Zero));
        var sample = Task.Run(() => sampler.Next(TimeSpan.FromSeconds(30)));
        sampler.Stop();
        sampler.Pause(false);
        Assert.Equal(MouseStep.Stop, await sample.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(sampler.CanApplySample);
        Assert.Equal(MouseStep.Stop, sampler.Next(TimeSpan.Zero));
    }

    [Fact]
    public void Reassigning_the_same_pause_state_does_not_interrupt_clicks()
    {
        var sampler = new ControllerMouseSampler(false);
        Assert.Equal(MouseStep.Reset, sampler.Next(TimeSpan.Zero));
        for (var i = 0; i < 10; i++)
        {
            sampler.Pause(false);
            Assert.Equal(MouseStep.Sample, sampler.Next(TimeSpan.Zero));
            Assert.True(sampler.CanApplySample);
        }
    }
}
