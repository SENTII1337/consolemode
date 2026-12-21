namespace ConsoleMode.Services;

internal readonly record struct ControllerPointerSample(string Source, double LeftX, double LeftY,
    double RightX, double RightY, bool A)
{
    internal bool Neutral => !A
        && LeftX * LeftX + LeftY * LeftY <= ControllerMouseMath.MoveDeadZone * ControllerMouseMath.MoveDeadZone
        && Math.Abs(RightX) <= ControllerMouseMath.ScrollDeadZone
        && Math.Abs(RightY) <= ControllerMouseMath.ScrollDeadZone;
}

/// <summary>One connected source owns an entire mouse gesture. Mirrored or other pads never add clicks.</summary>
internal sealed class ControllerPointerOwner
{
    private string? _source;
    private bool _ready;

    internal void Reset() { _source = null; _ready = false; }

    internal ControllerPointerSample Select(IReadOnlyList<ControllerPointerSample> pads)
    {
        if (!_ready)
        {
            if (pads.Count == 0) return default;
            for (var i = 0; i < pads.Count; i++)
                if (!pads[i].Neutral) return default;
            _ready = true;
            return default;
        }
        if (_source is not null)
        {
            for (var i = 0; i < pads.Count; i++)
                if (pads[i].Source == _source) return pads[i];
            Reset(); // Reconnection cannot finish another pad's held click.
            return default;
        }
        for (var i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            if (pad.Neutral) continue;
            _source = pad.Source;
            return pad;
        }
        return default;
    }
}

/// <summary>Arm the click recognizer after the owner has observed neutral input, preserving the first intentional tap.</summary>
internal sealed class ControllerPointerGesture
{
    private readonly ClickGesture _click = new();
    private string? _source;

    internal ClickEvent Update(ControllerPointerSample sample, TimeSpan now)
    {
        if (sample.Source is null) return Reset() ? ClickEvent.LeftUp : ClickEvent.None;
        if (_source != sample.Source)
        {
            _click.Reset();
            _click.Update(false, now);
            _source = sample.Source;
        }
        return _click.Update(sample.A, now);
    }

    internal bool Reset()
    {
        _source = null;
        return _click.Reset();
    }
}
