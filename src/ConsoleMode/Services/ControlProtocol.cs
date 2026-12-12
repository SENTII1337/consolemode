using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>
/// Wire format of the local control API (<see cref="ControlPipeService"/>): one JSON line in,
/// one JSON line out. Kept free of app state so it can be unit-tested.
/// <code>
/// → {"cmd":"status"}          // or "start", "stop", "show"
/// ← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
/// </code>
/// </summary>
public static class ControlProtocol
{
    public const string Status = "status";
    public const string Start = ProtocolService.StartAction;
    public const string Stop = ProtocolService.StopAction;
    public const string Show = ProtocolService.ShowAction;
    internal const int MaxRequestBytes = 4096;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>One command per connection. Bound memory before decoding UTF-8,
    /// including when a client never sends a line terminator.</summary>
    internal static async Task<string> ReadCommandAsync(Stream stream, CancellationToken token)
    {
        var buffer = new byte[MaxRequestBytes + 1];
        var used = 0;
        while (used < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(used), token).ConfigureAwait(false);
            if (read == 0) break;
            var end = buffer.AsSpan(used, read).IndexOfAny((byte)'\r', (byte)'\n');
            if (end >= 0)
            {
                used += end;
                break;
            }
            used += read;
        }
        if (used > MaxRequestBytes) return "";
        try { return ParseCommand(StrictUtf8.GetString(buffer, 0, used)); }
        catch (DecoderFallbackException) { return ""; }
    }

    /// <summary>The command of a request line, lower-cased; "" when the line isn't one.</summary>
    public static string ParseCommand(string? line)
    {
        if (line is null || line.Length > MaxRequestBytes || string.IsNullOrWhiteSpace(line)) return "";
        try
        {
            using var doc = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 16 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return "";
            string? value = null;
            foreach (var field in doc.RootElement.EnumerateObject())
            {
                if (!field.NameEquals("cmd")) continue;
                if (value is not null || field.Value.ValueKind != JsonValueKind.String) return "";
                value = field.Value.GetString()?.Trim().ToLowerInvariant();
            }
            return value is Status or Start or Stop or Show ? value : "";
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return "";
        }
    }

    internal static string Result(string cmd, bool active, bool starting, bool restoring, bool pending, string mode, string version)
    {
        string? error = cmd switch
        {
            Start when !active || starting || restoring => "console mode did not start",
            Stop when active || starting || restoring || pending => "restore did not finish",
            Status or Start or Stop or Show => null,
            _ => "unknown command"
        };
        return Reply(error is null, error, active, restoring, mode, version, pending);
    }

    public static string Reply(bool ok, string? error, bool active, bool restoring, string mode, string version, bool pending = false)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteBoolean("ok", ok);
            if (error is not null) json.WriteString("error", error);
            json.WriteBoolean("active", active);
            json.WriteBoolean("restoring", restoring);
            if (pending) json.WriteBoolean("restorePending", true);
            json.WriteString("mode", mode);
            json.WriteString("version", version);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
