namespace ConsoleMode.Services;

internal enum MouseStep { Reset, Sample, Stop }

/// <summary>One worker per mouse session. A pause interrupts the next sample, releases
/// any drag and waits without a timer until the menu closes or the session ends.</summary>
internal sealed class ControllerMouseSampler(bool paused)
{
    private readonly object _gate = new();
    private bool _paused = paused;
    private bool _reset = true;
    private bool _stopped;

    public void Pause(bool value)
    {
        lock (_gate)
        {
            if (_paused == value || _stopped) return;
            _paused = value;
            // Even a pause and resume between two samples must discard the previous gesture.
            _reset = true;
            Monitor.Pulse(_gate);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _stopped = true;
            Monitor.Pulse(_gate);
        }
    }

    public MouseStep Next(TimeSpan interval)
    {
        lock (_gate)
        {
            while (!_stopped)
            {
                if (_reset)
                {
                    _reset = false;
                    return MouseStep.Reset;
                }
                if (_paused) Monitor.Wait(_gate);
                else if (!Monitor.Wait(_gate, interval) && !_stopped && !_reset)
                    return MouseStep.Sample;
            }
            return MouseStep.Stop;
        }
    }

    public bool CanApplySample
    {
        get { lock (_gate) return !_stopped && !_paused && !_reset; }
    }
}
