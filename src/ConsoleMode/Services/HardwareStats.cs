using System.Globalization;

namespace ConsoleMode.Services;

/// <summary>One reading of the PC for the FPS counter (HardwareMonitor). null = not available on this machine.</summary>
public sealed record HardwareSample
{
    public double? CpuUsage { get; init; }
    public double? CpuClockMhz { get; init; }
    public double? GpuUsage { get; init; }
    public double? GpuClockMhz { get; init; }
    public double? GpuTempC { get; init; }
    public double? VramUsedMb { get; init; }
    public double? VramTotalMb { get; init; }
    public double? RamUsedMb { get; init; }
    public double? RamTotalMb { get; init; }
}

/// <summary>
/// Reads the "GPU Engine" / "GPU Adapter Memory" performance counter instances the way Task Manager
/// does: an adapter's usage is its busiest engine, each engine summed over every process.
/// </summary>
public static class GpuCounters
{
    /// <summary>The adapter the game runs on (the busiest one) and the engine node to read its clock from.</summary>
    public readonly record struct Adapter(string Key, uint LuidLow, int LuidHigh, uint Node, double Usage);

    /// <summary>
    /// <paramref name="engines"/>: "\GPU Engine(*)\Utilization Percentage" instances, e.g.
    /// pid_1234_luid_0x00000000_0x0000D1E4_phys_0_eng_0_engtype_3D. <paramref name="dedicated"/>:
    /// "\GPU Adapter Memory(*)\Dedicated Usage" (luid_…_phys_0), the tie-break when every GPU is idle.
    /// </summary>
    public static Adapter? Busiest(IEnumerable<(string Instance, double Value)> engines, IEnumerable<(string Instance, double Value)>? dedicated = null)
    {
        var sample = new Accumulator();
        foreach (var (name, value) in engines) sample.AddEngine(name, value);
        if (dedicated is not null)
            foreach (var (name, value) in dedicated) sample.AddMemory(name, value);
        return sample.Busiest();
    }

    /// <summary>Dedicated memory in use by one adapter, in MiB.</summary>
    public static double? DedicatedMb(IEnumerable<(string Instance, double Value)> dedicated, string adapterKey)
    {
        if (!TryAdapter(adapterKey, out var selected, out _)) return null;
        foreach (var (name, value) in dedicated)
            if (Valid(value) && TryAdapter(name, out var adapter, out _) && adapter == selected)
                return value / (1024 * 1024);
        return null;
    }

    private readonly record struct Id(uint High, uint Low, uint Physical)
    {
        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"luid_0x{High:x8}_0x{Low:x8}_phys_{Physical}");
    }

    /// <summary>Collect numeric keys directly from the counter buffer. Clear between
    /// samples to reuse storage without keeping any names or processes alive.</summary>
    internal sealed class Accumulator
    {
        private readonly Dictionary<(Id Adapter, uint Node), (double Sum, bool Is3D)> _engines = [];
        private readonly Dictionary<Id, double> _memory = [];
        private readonly Dictionary<Id, (uint Node, bool Is3D, double Usage)> _adapters = [];

        public void Clear()
        {
            _engines.Clear();
            _memory.Clear();
            _adapters.Clear();
        }

        public void AddEngine(ReadOnlySpan<char> instance, double value)
        {
            if (!Valid(value) || !TryAdapter(instance, out var id, out var rest)
                || !Eat(ref rest, "_eng_") || !Number(ref rest, out var node)
                || !Eat(ref rest, "_engtype_") || rest.IsEmpty) return;
            var key = (id, node);
            var prior = _engines.GetValueOrDefault(key);
            var is3D = rest.Equals("3D", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("3D#", StringComparison.OrdinalIgnoreCase);
            _engines[key] = (prior.Sum + value, prior.Is3D || is3D);
        }

        public void AddMemory(ReadOnlySpan<char> instance, double value)
        {
            if (Valid(value) && TryAdapter(instance, out var id, out _)) _memory[id] = value;
        }

        public Adapter? Busiest()
        {
            _adapters.Clear();
            foreach (var ((id, node), (usage, is3D)) in _engines)
            {
                if (!_adapters.TryGetValue(id, out var previous))
                {
                    _adapters[id] = (node, is3D, usage);
                    continue;
                }
                // Prefer the first 3D node for the clock. Without one use the busiest engine.
                var prefer = is3D
                    ? !previous.Is3D || node < previous.Node
                    : !previous.Is3D && (usage > previous.Usage || usage == previous.Usage && node < previous.Node);
                _adapters[id] = (prefer ? node : previous.Node, previous.Is3D || is3D, Math.Max(previous.Usage, usage));
            }

            Id selected = default;
            var best = -1d;
            uint clockNode = 0;
            foreach (var (id, values) in _adapters)
            {
                var usage = Math.Min(100, values.Usage);
                if (usage < best || usage == best && _memory.GetValueOrDefault(id) <= _memory.GetValueOrDefault(selected))
                    continue;
                selected = id;
                best = usage;
                clockNode = values.Node;
            }
            return best < 0 ? null : new Adapter(selected.ToString(), selected.Low, unchecked((int)selected.High), clockNode, best);
        }

        public double? DedicatedMb(string adapterKey) =>
            TryAdapter(adapterKey, out var id, out _) && _memory.TryGetValue(id, out var bytes)
                ? bytes / (1024 * 1024) : null;
    }

    private static bool Valid(double value) => value >= 0 && double.IsFinite(value);

    // Names include a dynamic PID prefix and often repeat the same adapter hundreds of times.
    private static bool TryAdapter(ReadOnlySpan<char> text, out Id id, out ReadOnlySpan<char> rest)
    {
        id = default;
        const string prefix = "luid_0x";
        var offset = text.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        rest = offset < 0 ? default : text[(offset + prefix.Length)..];
        if (!Hex(ref rest, out var high) || !Eat(ref rest, "_0x") || !Hex(ref rest, out var low)
            || !Eat(ref rest, "_phys_") || !Number(ref rest, out var physical)) return false;
        id = new Id(high, low, physical);
        return true;
    }

    private static bool Eat(ref ReadOnlySpan<char> text, string prefix)
    {
        if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        text = text[prefix.Length..];
        return true;
    }

    private static bool Number(ref ReadOnlySpan<char> text, out uint value)
    {
        var length = 0;
        while (length < text.Length && char.IsAsciiDigit(text[length])) length++;
        if (!uint.TryParse(text[..length], NumberStyles.None, CultureInfo.InvariantCulture, out value)) return false;
        text = text[length..];
        return true;
    }

    private static bool Hex(ref ReadOnlySpan<char> text, out uint value)
    {
        value = 0;
        if (text.Length < 8 || !uint.TryParse(text[..8], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
            return false;
        text = text[8..];
        return true;
    }
}
