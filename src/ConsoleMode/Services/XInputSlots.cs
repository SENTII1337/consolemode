namespace ConsoleMode.Services;

/// <summary>Reading an empty XInput slot costs a device lookup, so ask it again only once a second.
/// A connected pad is read on every poll. Keep one instance per polling thread.</summary>
internal sealed class XInputSlots
{
    private const long RetryMs = 1000;
    private readonly long[] _next = new long[4];

    public bool IsDue(uint slot, long now) => now >= _next[slot];

    public void Record(uint slot, bool connected, long now) => _next[slot] = connected ? 0 : now + RetryMs;

    public void Reset() => Array.Clear(_next);
}
