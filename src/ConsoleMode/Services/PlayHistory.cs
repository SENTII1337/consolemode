using System.Globalization;
using System.Text.Json;

namespace ConsoleMode.Services;

internal sealed record PlayRecord(string Key, string Name, long StartedUtc, long Seconds,
    int? CpuPercent = null, int? GpuPercent = null)
{
    internal static string Id(GameKey game) => game.IsProgram ? $"exe:{game.ExecutableId}"
        : $"steam:{game.SteamAppId.ToString(CultureInfo.InvariantCulture)}";

    internal bool Valid => Key is not null && (Key.StartsWith("steam:", StringComparison.Ordinal)
            && int.TryParse(Key.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var appId) && appId > 0
            || Key.StartsWith("exe:", StringComparison.Ordinal) && Key.Length == 68 && Key[4..].All(char.IsAsciiHexDigit))
        && StartedUtc is > 0 and < 253402214400 && Seconds is > 0 and <= 31_536_000
        && CpuPercent is null or >= 0 and <= 100 && GpuPercent is null or >= 0 and <= 100
        && SafeTitle(Name) is not null;

    internal static string? SafeTitle(string? title) => SteamMetadata.DisplayName(title) is { Length: <= 180 } name
        && !name.Contains('\\') && !name.Contains(":/", StringComparison.Ordinal)
        && !name.StartsWith('/') ? name : null;

    internal static Dictionary<string, long> Recent(IEnumerable<PlayRecord> entries) =>
        entries.GroupBy(entry => entry.Key).ToDictionary(group => group.Key, group => group.Max(entry => entry.StartedUtc));
}

/// <summary>Count only intervals bracketed by two positive, adjacent observations.
/// Wall time labels a session. A monotonic clock measures its duration. No timer
/// or hardware sampler is created for history.</summary>
internal sealed class PlayHistory(string file, Action<Exception> report)
{
    internal const int Limit = 100;
    private const int MaxBytes = 512 * 1024;
    private const int MaxGapMs = 12_000;
    private readonly object _gate = new();
    private Span? _current;
    private volatile bool _enabled;
    internal bool Enabled => _enabled;
    internal bool WriteFailed { get; private set; }

    internal void Configure(bool enabled)
    {
        lock (_gate)
        {
            _enabled = enabled;
            if (!enabled) _current = null;
        }
    }

    internal void Observe(GameKey? game, long tick, long utc, Func<GameKey, string?> name, HardwareSample? sample)
    {
        if (!_enabled) return;
        lock (_gate)
        {
            if (!_enabled) return;
            if (game is null)
            {
                if (_current is not null) _current.LastTick = null;
                return;
            }
            if (_current is { } current && (current.Game != game || tick - current.LastConfirmed > 120_000))
                Finish();
            if (game == GameKey.None) return;
            if (_current is null)
            {
                _current = new(game, PlayRecord.SafeTitle(name(game)) ?? PlayRecord.Id(game), utc, tick);
                return;
            }
            _current.Observe(tick, sample);
        }
    }

    internal void Stop()
    {
        lock (_gate)
        {
            Finish();
            _enabled = false;
        }
    }

    internal void Clear()
    {
        lock (_gate)
        {
            File.Delete(file);
            _current = null;
            WriteFailed = false;
        }
    }

    internal void Delete(PlayRecord record)
    {
        lock (_gate)
        {
            var entries = Read().ToList();
            if (!entries.Remove(record)) return;
            if (entries.Count == 0) File.Delete(file);
            else AtomicFile.WriteText(file, JsonSerializer.Serialize(entries), flushToDisk: false);
        }
    }

    internal PlayRecord[] Read()
    {
        lock (_gate)
        {
            if (!File.Exists(file)) return [];
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (input.Length is <= 0 or > MaxBytes) throw new InvalidDataException();
            var bytes = new byte[(int)input.Length];
            input.ReadExactly(bytes);
            var records = JsonSerializer.Deserialize<PlayRecord[]>(bytes);
            if (records is null || records.Length > Limit || records.Any(record => record is not { Valid: true }))
                throw new InvalidDataException();
            return records;
        }
    }

    private void Finish()
    {
        var entry = _current?.Record();
        _current = null;
        if (entry is not { Valid: true }) return;
        try
        {
            var updated = Read().Prepend(entry).Take(Limit).ToArray();
            AtomicFile.WriteText(file, JsonSerializer.Serialize(updated), flushToDisk: false);
            WriteFailed = false;
        }
        catch (Exception ex)
        {
            WriteFailed = true;
            report(ex);
        }
    }

    private sealed class Span(GameKey game, string title, long start, long firstTick)
    {
        internal readonly GameKey Game = game;
        internal long? LastTick = firstTick;
        internal long LastConfirmed = firstTick;
        private long _milliseconds;
        private Average _cpu, _gpu;

        internal void Observe(long tick, HardwareSample? sample)
        {
            if (LastTick is { } previous && tick - previous is > 0 and <= MaxGapMs)
            {
                _milliseconds += tick - previous;
                _cpu.Add(sample?.CpuUsage);
                _gpu.Add(sample?.GpuUsage);
            }
            LastTick = LastConfirmed = tick;
        }

        internal PlayRecord Record() => new(PlayRecord.Id(Game), title, start, _milliseconds / 1000, _cpu.Value, _gpu.Value);
    }

    private struct Average
    {
        private double _sum;
        private int _count;
        internal void Add(double? sample)
        {
            if (sample is not (>= 0 and <= 100)) return;
            _sum += sample.Value;
            _count++;
        }
        internal readonly int? Value => _count == 0 ? null : (int)Math.Round(_sum / _count);
    }
}
