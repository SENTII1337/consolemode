namespace ConsoleMode.Services;

/// <summary>The session menu shows a control only after a usable result from its capability probe.
/// Not quick (the tour): all of them.</summary>
internal readonly record struct QuickMenuOptions(bool Quick, bool Display, bool Modes, bool Hdr,
    bool Outputs, int Volume)
{
    internal bool ShowMode => !Quick || Display && Modes;
    internal bool ShowHdr => !Quick || Display && Hdr;
    internal bool ShowAudio => !Quick || Outputs;
    internal bool ShowVolume => !Quick || Volume is >= 0 and <= 100;

    internal static (bool Modes, bool Audio) Probe(bool hasDisplay, bool canSwitchAudio,
        Func<bool> modes, Func<bool> outputs, Action<Exception> onFailure)
    {
        bool Available(Func<bool> probe)
        {
            try { return probe(); }
            catch (Exception ex) { onFailure(ex); return false; }
        }
        return (hasDisplay && Available(modes), canSwitchAudio && Available(outputs));
    }
}
