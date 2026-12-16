using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services.Tv;

/// <summary>Samsung consumer IP Remote, HTTPS JSON-RPC on port 1516 (2020+).</summary>
public sealed class SamsungIpControl(HttpClient http, Uri endpoint,
    TimeSpan? selectionTimeout = null, TimeSpan? retryDelay = null, TimeSpan? powerTimeout = null)
{
    private int _id;
    private readonly TimeSpan _powerTimeout = PositiveDuration(powerTimeout ?? TimeSpan.FromSeconds(20), nameof(powerTimeout));
    private readonly TimeSpan _selectionTimeout = PositiveDuration(selectionTimeout ?? TimeSpan.FromSeconds(15), nameof(selectionTimeout));
    private readonly TimeSpan _retryDelay = PositiveDuration(retryDelay ?? TimeSpan.FromMilliseconds(500), nameof(retryDelay));
    public bool AuthorizationRejected { get; private set; }
    internal bool ConfirmedWakeCommand { get; private set; }

    public static Uri Endpoint(string host)
    {
        if (!SamsungDiscovery.IsLocalHost(host))
            throw new TvControlException(LocalizationService.Get("TvSamsungIpInvalid"));
        return new Uri($"https://{host.Trim()}:1516/");
    }

    public async Task<string> PairAsync(CancellationToken ct)
    {
        var result = await CallAsync("createAccessToken", null, null, ct);
        if (result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("AccessToken", out var value)
            || value.ValueKind != JsonValueKind.String || !SamsungPairingStore.ValidToken(value.GetString()))
            throw new TvControlException(LocalizationService.Get("TvSamsungPairRequired"));
        return value.GetString()!;
    }

    /// <summary>A remembered HDMI source can be reported in standby: confirm power separately first.</summary>
    public async Task TurnOnAndSelectAsync(string token, int input, CancellationToken ct)
    {
        if (input is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(input));
        await TurnOnAndSelectAsync(token, _ => Task.FromResult(input), ct);
    }

    /// <summary>Resolve HDMI only after power-on, since standby may hide the TV from Windows.</summary>
    public async Task<int> TurnOnAndSelectAsync(string token,
        Func<CancellationToken, Task<int>> detectInput, CancellationToken ct)
    {
        await PowerOnAsync(token, ct);
        var input = await detectInput(ct);
        await SelectAsync(token, input, ct);
        return input;
    }

    /// <summary>May run before Windows can enumerate the TV's HDMI connection.</summary>
    public async Task PowerOnAsync(string token, CancellationToken ct)
    {
        ConfirmedWakeCommand = false;
        var acknowledged = false;
        using var wake = CancellationTokenSource.CreateLinkedTokenSource(ct);
        wake.CancelAfter(_powerTimeout);
        try
        {
            var requested = false;
            while (true)
            {
                wake.Token.ThrowIfCancellationRequested();
                var sending = false;
                try
                {
                    var state = await CallAsync("powerControl", token, null, wake.Token);
                    wake.Token.ThrowIfCancellationRequested();
                    if (IsPoweredOn(state))
                    {
                        ConfirmedWakeCommand = acknowledged;
                        return;
                    }
                    if (!requested)
                    {
                        // Never toggle or repeat a command after an uncertain transport failure.
                        requested = sending = true;
                        var reply = await CallAsync("powerControl", token, null, wake.Token, power: "powerOn");
                        acknowledged = IsPoweredOff(state) && IsPoweredOn(reply);
                    }
                }
                catch (Exception ex) when (IsTransientRemoteError(ex) && !(sending && ex is TvControlException))
                {
                    // A warming TV may reset a read, or close the connection after accepting powerOn.
                    // An explicit rejection of the power command, however, must abort immediately.
                    wake.Token.ThrowIfCancellationRequested();
                }
                await Task.Delay(_retryDelay, wake.Token);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TvControlException(LocalizationService.Get("TvSamsungPowerUnconfirmed"));
        }
    }

    private static bool IsPoweredOn(JsonElement result) =>
        result.ValueKind == JsonValueKind.Object && result.TryGetProperty("power", out var value)
        && value.ValueKind == JsonValueKind.String && value.GetString() == "powerOn";

    private static bool IsPoweredOff(JsonElement result) =>
        result.ValueKind == JsonValueKind.Object && result.TryGetProperty("power", out var value)
        && value.ValueKind == JsonValueKind.String && value.GetString() == "powerOff";

    // Called only with a consumed session proof. A switched input, unreadable power
    // state, or an expired pairing must leave the panel alone. No toggles or retries.
    internal async Task<bool> StandbyAsync(string token, int input, CancellationToken ct)
    {
        if (input is < 1 or > 4 || !SamsungPairingStore.ValidToken(token)) return false;
        ct.ThrowIfCancellationRequested();
        if (!IsPoweredOn(await CallAsync("powerControl", token, null, ct))) return false;
        if (!IsSource(await CallAsync("getTVStates", token, null, ct), $"HDMI{input}")) return false;
        ct.ThrowIfCancellationRequested();
        await CallAsync("powerControl", token, null, ct, power: "powerOff");
        await Task.Delay(_retryDelay, ct);
        return IsPoweredOff(await CallAsync("powerControl", token, null, ct));
    }

    public async Task SelectAsync(string token, int input, CancellationToken ct)
    {
        if (input is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(input));
        var source = $"HDMI{input}";
        using var selection = CancellationTokenSource.CreateLinkedTokenSource(ct);
        selection.CancelAfter(_selectionTimeout);
        Exception? lastTransient = null;
        var currentMethod = "inputSourceControl";
        try
        {
            // Standby can report a cached HDMI source while Smart Hub is still visible.
            // Always send the explicit, idempotent source command after confirmed power-on.
            while (true)
            {
                try
                {
                    await CallAsync("inputSourceControl", token, source, selection.Token);
                    break;
                }
                catch (Exception ex) when (CanRetryInput(ex, selection.Token))
                {
                    lastTransient = ex;
                    await Task.Delay(_retryDelay, selection.Token);
                }
            }

            currentMethod = "getTVStates";
            lastTransient = null;
            while (true)
            {
                await Task.Delay(_retryDelay, selection.Token);
                try
                {
                    if (IsSource(await CallAsync("getTVStates", token, null, selection.Token), source)) return;
                }
                catch (Exception ex) when (CanRetryInput(ex, selection.Token))
                {
                    lastTransient = ex;
                }
            }
        }
        catch (Exception ex) when (selection.IsCancellationRequested && IsTransientRemoteError(ex))
        {
            ct.ThrowIfCancellationRequested();
            throw new TvControlException(LocalizationService.Get("TvSamsungInputUnconfirmed", input),
                currentMethod, (ex as TvControlException)?.RpcCode ?? (lastTransient as TvControlException)?.RpcCode);
        }
    }

    private static bool CanRetryInput(Exception error, CancellationToken selectionToken) =>
        !selectionToken.IsCancellationRequested && IsTransientRemoteError(error);

    private static bool IsTransientRemoteError(Exception error) => error switch
    {
        TvControlException rpc => rpc.RpcCode is -32002 or -32003,
        // Q77D may reset the TLS connection after confirming powerOn while its input
        // service is still booting. Only transport failures and per-call timeouts retry.
        HttpRequestException => true,
        HttpIOException => true,
        OperationCanceledException => true,
        _ => false
    };

    private static TimeSpan PositiveDuration(TimeSpan value, string name) =>
        value > TimeSpan.Zero && value.TotalMilliseconds <= int.MaxValue
            ? value : throw new ArgumentOutOfRangeException(name);

    private static bool IsSource(JsonElement result, string source) =>
        result.ValueKind == JsonValueKind.Object && result.TryGetProperty("inputSource", out var value)
        && value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), source, StringComparison.OrdinalIgnoreCase);

    private async Task<JsonElement> CallAsync(string method, string? token, string? source, CancellationToken ct,
        string? power = null)
    {
        AuthorizationRejected = false;
        var id = ++_id;
        var body = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method };
        if (token is not null)
        {
            var parameters = new Dictionary<string, object> { ["AccessToken"] = token };
            if (source is not null) parameters["inputSource"] = source;
            if (power is not null) parameters["power"] = power;
            body["params"] = parameters;
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        // The Q77D IP Control server rejects requests without an explicit JSON Accept header.
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.ConnectionClose = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (token is not null) timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        // Read a bounded body before interpreting the status: firmware may return JSON-RPC
        // errors with a non-2xx status or an empty HTTP error rather than JSON.
        if (response.Content.Headers.ContentLength > 65536)
            throw new TvControlException(LocalizationService.Get("TvSamsungIpFailure"), method);
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var content = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
        {
            if (content.Length + read > 65536) throw new TvControlException(LocalizationService.Get("TvSamsungIpFailure"), method);
            content.Write(buffer, 0, read);
        }
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            AuthorizationRejected = true;
            throw new TvControlException(LocalizationService.Get("TvSamsungPairRequired"), method);
        }
        JsonDocument json;
        try { json = JsonDocument.Parse(content.GetBuffer().AsMemory(0, (int)content.Length)); }
        catch (JsonException)
        {
            throw ResponseFailure(response, method);
        }
        using var document = json;
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object || DuplicateFields(root)) throw ResponseFailure(response, method);
        // Q77D echoes numeric request ids as JSON strings. Some firmware omits the id.
        // Validate error responses too, before deciding whether their code permits retry.
        if (root.TryGetProperty("id", out var replyId) && !MatchesId(replyId, id))
            throw new TvControlException(LocalizationService.Get("TvSamsungIpFailure"), method);
        if (root.TryGetProperty("error", out var error) || root.TryGetProperty("code", out _))
        {
            if (error.ValueKind != JsonValueKind.Object) error = root;
            if (DuplicateFields(error)) throw ResponseFailure(response, method);
            var code = error.TryGetProperty("code", out var number) && number.ValueKind == JsonValueKind.Number
                && number.TryGetInt32(out var n) ? n : 0;
            AuthorizationRejected = code is -32010 or -32700;
            throw new TvControlException(LocalizationService.Get(code switch
            {
                -32010 or -32700 => "TvSamsungPairRequired",
                -32601 or -32001 => method == "powerControl" ? "TvSamsungPowerUnconfirmed" : "TvSamsungInputUnsupported",
                _ => "TvSamsungIpFailure"
            }), method, code);
        }
        if (!response.IsSuccessStatusCode) throw ResponseFailure(response, method);
        if (!root.TryGetProperty("result", out var result)
            || (result.ValueKind == JsonValueKind.Object && DuplicateFields(result)))
            throw new TvControlException(LocalizationService.Get("TvSamsungIpFailure"), method);
        return result.Clone();
    }

    private static bool DuplicateFields(JsonElement obj)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in obj.EnumerateObject())
            if (!names.Add(field.Name)) return true;
        return false;
    }

    private static bool MatchesId(JsonElement value, int expected) => value.ValueKind switch
    {
        JsonValueKind.Number => value.TryGetInt32(out var actual) && actual == expected,
        JsonValueKind.String => value.GetString() == expected.ToString(CultureInfo.InvariantCulture),
        _ => false
    };

    private static TvControlException ResponseFailure(HttpResponseMessage response, string method) => new(
        response.IsSuccessStatusCode ? LocalizationService.Get("TvSamsungIpFailure")
            : LocalizationService.Get("TvSamsungHttpFailure", (int)response.StatusCode), method);
}
