using System.Globalization;
using System.Text.Json;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>RTSS has two independent settings. Either command can fail after modifying
/// the first one, so the original pair must survive every change until verified.</summary>
internal sealed class RtssLimitSession(string path, Func<bool> ensureReady, Func<string[], string> cli)
{
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true
    };

    public bool RestorePending { get; private set; }

    public void SetLimit(int fps, ConsoleRuntimeState state)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fps);
        lock (_gate)
        {
            if (RestorePending || (state.RtssBackup is null && File.Exists(path)))
                throw new InvalidOperationException("Restauração anterior do RTSS pendente.");
            if (!ensureReady()) throw new InvalidOperationException("RTSS indisponível.");

            if (SessionMenuMath.NeedsRtssBackup(state.RtssLimitApplied) && state.RtssBackup is null)
            {
                var original = ReadCurrent();
                RecoveryFile.WriteText(path, JsonSerializer.Serialize(original, Options), overwrite: false);
                state.RtssBackup = original;
            }

            // Either command may fail after modifying the driver. Do not let a
            // previous successful value suppress the next attempt to restore it.
            state.RtssLimitApplied = false;
            if (fps > 0) cli(["limit:set", fps.ToString(CultureInfo.InvariantCulture)]);
            cli(["limiter:set", fps > 0 ? "1" : "0"]);
            state.FpsLimit = fps;
            state.RtssLimitApplied = true;
        }
    }

    public void Restore(ConsoleRuntimeState state)
    {
        lock (_gate)
        {
            if (state.RtssBackup is null && !File.Exists(path))
            {
                RestorePending = false;
                return;
            }
            RestorePending = true;
            var original = state.RtssBackup ?? JsonSerializer.Deserialize<RtssBackup>(RecoveryFile.ReadText(path), Options);
            if (original is null || original.FramerateLimit < 0)
                throw new InvalidDataException("Cópia do RTSS inválida.");
            if (!ensureReady()) throw new InvalidOperationException("RTSS indisponível.");

            cli(["limit:set", original.FramerateLimit.ToString(CultureInfo.InvariantCulture)]);
            cli(["limiter:set", original.LimiterEnabled ? "1" : "0"]);
            var actual = ReadCurrent();
            if (actual.FramerateLimit != original.FramerateLimit || actual.LimiterEnabled != original.LimiterEnabled)
                throw new InvalidOperationException("RTSS não confirmou os valores originais.");

            File.Delete(path);
            state.RtssBackup = null;
            state.FpsLimit = 0;
            state.RtssLimitApplied = false;
            RestorePending = false;
        }
    }

    private RtssBackup ReadCurrent()
    {
        if (!int.TryParse(cli(["limit:get"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) || limit < 0)
            throw new InvalidDataException("Limite de FPS inválido.");
        var raw = cli(["limiter:get"]);
        if (!bool.TryParse(raw, out var enabled))
        {
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw new InvalidDataException("Estado do limitador inválido.");
            enabled = value != 0;
        }
        return new RtssBackup
        {
            FramerateLimit = limit,
            LimiterEnabled = enabled,
            SavedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture)
        };
    }
}
