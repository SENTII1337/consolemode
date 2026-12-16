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

    // The original file stays immutable for older builds. A separate receipt belongs
    // to this exact backup, and exists only after both RTSS settings were verified.
    private string ReceiptPath => path + ".applied";
    public bool RestorePending { get; private set; }

    public bool SetLimit(int fps, ConsoleRuntimeState state, bool preserveExternal = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fps);
        lock (_gate)
        {
            if (RestorePending || (state.RtssBackup is null && File.Exists(path)))
                throw new InvalidOperationException("Restauração anterior do RTSS pendente.");
            if (!ensureReady()) throw new InvalidOperationException("RTSS indisponível.");

            var current = ReadCurrent();
            if (state.RtssBackup is { } saved && ExternallyChanged(saved, current))
            {
                Release(state);
                // Automatic profile changes must not take over a manual adjustment.
                if (preserveExternal)
                {
                    state.FpsLimit = current.LimiterEnabled ? current.FramerateLimit : 0;
                    return false;
                }
            }
            if (state.RtssBackup is null)
            {
                File.Delete(ReceiptPath);
                RecoveryFile.WriteText(path, JsonSerializer.Serialize(current, Options), overwrite: false);
                state.RtssBackup = current;
            }

            // Either command may fail after changing the first value. While a pair
            // is incomplete, the immutable original is the only recovery target.
            File.Delete(ReceiptPath);
            state.RtssLimitApplied = false;
            if (fps > 0) cli(["limit:set", fps.ToString(CultureInfo.InvariantCulture)]);
            cli(["limiter:set", fps > 0 ? "1" : "0"]);
            var actual = ReadCurrent();
            if (actual.LimiterEnabled != (fps > 0) || actual.FramerateLimit != (fps > 0 ? fps : current.FramerateLimit))
                throw new InvalidOperationException("RTSS não confirmou o limite solicitado.");
            actual.SavedAt = state.RtssBackup.SavedAt;
            RecoveryFile.WriteText(ReceiptPath, JsonSerializer.Serialize(actual, Options), overwrite: false);
            state.FpsLimit = fps;
            state.RtssLimitApplied = true;
            return true;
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

            if (ExternallyChanged(original, null))
            {
                Release(state);
                return;
            }

            File.Delete(ReceiptPath);
            cli(["limit:set", original.FramerateLimit.ToString(CultureInfo.InvariantCulture)]);
            cli(["limiter:set", original.LimiterEnabled ? "1" : "0"]);
            var actual = ReadCurrent();
            if (actual.FramerateLimit != original.FramerateLimit || actual.LimiterEnabled != original.LimiterEnabled)
                throw new InvalidOperationException("RTSS não confirmou os valores originais.");

            Release(state);
        }
    }

    private bool ExternallyChanged(RtssBackup original, RtssBackup? current)
    {
        string json;
        try { json = RecoveryFile.ReadText(ReceiptPath); }
        catch (FileNotFoundException) { return false; }
        var applied = JsonSerializer.Deserialize<RtssBackup>(json, Options);
        if (applied is null || applied.FramerateLimit < 0 || string.IsNullOrEmpty(applied.SavedAt)
            || applied.SavedAt != original.SavedAt)
            throw new InvalidDataException("Registro de aplicação do RTSS inválido.");
        current ??= ReadCurrent();
        return applied.FramerateLimit != current.FramerateLimit || applied.LimiterEnabled != current.LimiterEnabled;
    }

    private void Release(ConsoleRuntimeState state)
    {
        File.Delete(path);
        state.RtssBackup = null;
        state.FpsLimit = 0;
        state.RtssLimitApplied = false;
        RestorePending = false;
        File.Delete(ReceiptPath);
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
