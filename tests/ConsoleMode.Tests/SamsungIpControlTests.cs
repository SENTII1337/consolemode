using System.Net;
using System.Text;
using System.Text.Json;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class SamsungIpControlTests
{
    private sealed class Handler(Func<JsonElement, object> reply, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<JsonElement> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            // Samsung Q77D returns HTTP 400 with an empty body if this header is missing.
            if (!request.Headers.Accept.Any(value => value.MediaType == "application/json"))
                return new(HttpStatusCode.BadRequest) { Content = new StringContent("") };
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = json.RootElement.Clone();
            Requests.Add(root);
            return new(status) { Content = new StringContent(JsonSerializer.Serialize(reply(root)), Encoding.UTF8, "application/json") };
        }
    }

    private sealed class RawHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static object Result(JsonElement request, object value) => new { id = request.GetProperty("id").GetInt32(), result = value };
    private static SamsungIpControl Remote(HttpClient http, TimeSpan? selectionTimeout = null, TimeSpan? retryDelay = null) =>
        new(http, SamsungIpControl.Endpoint("192.168.1.50"), selectionTimeout, retryDelay);

    [Theory]
    [InlineData("powerOn", "powerOn", false)]
    [InlineData("unknown", "powerOn", false)]
    [InlineData("powerOff", "accepted", false)]
    [InlineData("powerOff", "powerOn", true)]
    public async Task Wake_proof_requires_explicit_off_acknowledged_on_and_fresh_readback(string initial, string ack, bool expected)
    {
        var requested = false;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("params").TryGetProperty("power", out var setter))
            {
                Assert.Equal("powerOn", setter.GetString());
                requested = true;
                return Result(r, new { power = ack });
            }
            return Result(r, new { power = requested ? "powerOn" : initial });
        });
        using var http = new HttpClient(handler);
        var remote = Remote(http, retryDelay: TimeSpan.FromMilliseconds(1));
        await remote.PowerOnAsync("test-token", default);
        Assert.Equal(expected, remote.ConfirmedWakeCommand);
        await remote.PowerOnAsync("test-token", default);
        Assert.False(remote.ConfirmedWakeCommand);
    }

    [Theory]
    [InlineData("powerOn", "HDMI3", "powerOff", 1, true)]
    [InlineData("powerOn", "HDMI3", "powerOn", 1, false)]
    [InlineData("powerOn", "HDMI2", "powerOff", 0, false)]
    [InlineData("powerOff", "HDMI3", "powerOff", 0, false)]
    [InlineData("unknown", "HDMI3", "powerOff", 0, false)]
    public async Task Standby_sends_one_discrete_command_only_on_current_input_and_checks_the_result(
        string power, string input, string after, int writes, bool confirmed)
    {
        var sent = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "getTVStates") return Result(r, new { inputSource = input });
            Assert.Equal("powerControl", r.GetProperty("method").GetString());
            if (r.GetProperty("params").TryGetProperty("power", out var setter))
            {
                Assert.Equal("powerOff", setter.GetString());
                sent++;
                return Result(r, new { power = "powerOff" });
            }
            return Result(r, new { power = sent > 0 ? after : power });
        });
        using var http = new HttpClient(handler);
        var remote = Remote(http, retryDelay: TimeSpan.FromMilliseconds(1));
        Assert.Equal(confirmed, await remote.StandbyAsync("test-token", 3, default));
        Assert.Equal(writes, sent);
    }

    [Fact]
    public async Task Standby_does_not_repeat_a_write_on_an_uncertain_connection()
    {
        var sent = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("params").TryGetProperty("power", out _)) { sent++; throw new HttpRequestException(); }
            return Result(r, new { inputSource = "HDMI3", power = "powerOn" });
        });
        using var http = new HttpClient(handler);
        var remote = Remote(http);
        await Assert.ThrowsAsync<HttpRequestException>(() => remote.StandbyAsync("test-token", 3, default));
        Assert.Equal(1, sent);
    }

    [Fact]
    public async Task Pairing_omits_params_and_returns_token()
    {
        using var handler = new Handler(r => Result(r, new { AccessToken = "test-token" }));
        using var http = new HttpClient(handler);
        Assert.Equal("test-token", await Remote(http).PairAsync(default));
        Assert.False(handler.Requests.Single().TryGetProperty("params", out _));
        Assert.Equal("createAccessToken", handler.Requests[0].GetProperty("method").GetString());
    }

    [Fact]
    public async Task Firmware_can_return_pairing_result_without_id()
    {
        using var handler = new Handler(_ => new { result = new { AccessToken = "test-token" } });
        using var http = new HttpClient(handler);
        Assert.Equal("test-token", await Remote(http).PairAsync(default));
    }

    [Fact]
    public async Task Q77d_pairs_and_confirms_input_with_string_response_ids()
    {
        var selected = false;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "inputSourceControl") selected = true;
            return new
            {
                jsonrpc = "2.0",
                id = r.GetProperty("id").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture),
                result = new { AccessToken = "test-token", inputSource = selected ? "HDMI3" : "TV" }
            };
        });
        using var http = new HttpClient(handler);
        var remote = Remote(http);
        var token = await remote.PairAsync(default);
        Assert.Equal("test-token", token);
        await remote.SelectAsync(token, 3, default);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Firmware_can_confirm_input_without_id()
    {
        using var handler = new Handler(_ => new { result = new { inputSource = "HDMI3" } });
        using var http = new HttpClient(handler);
        await Remote(http).SelectAsync("test-token", 3, default);
        Assert.Equal(new[] { "inputSourceControl", "getTVStates" }, handler.Requests.Select(r => r.GetProperty("method").GetString()));
    }

    [Theory]
    [InlineData(400, "")]
    [InlineData(502, "<html>Bad gateway</html>")]
    public async Task Non_json_http_errors_are_localized(int status, string body)
    {
        using var handler = new RawHandler((HttpStatusCode)status, body);
        using var http = new HttpClient(handler);
        var ex = await Assert.ThrowsAsync<TvControlException>(() => Remote(http).PairAsync(default));
        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungHttpFailure", status), ex.Message);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Http_authorization_errors_require_pairing(int status)
    {
        using var handler = new RawHandler((HttpStatusCode)status, "");
        using var http = new HttpClient(handler);
        var remote = Remote(http);
        await Assert.ThrowsAsync<TvControlException>(() => remote.SelectAsync("test-token", 3, default));
        Assert.True(remote.AuthorizationRejected);
    }

    [Fact]
    public async Task Rpc_authorization_error_is_read_from_http_error_body()
    {
        using var handler = new Handler(_ => new { code = -32010, message = "Unauthorized" }, HttpStatusCode.BadRequest);
        using var http = new HttpClient(handler);
        var remote = Remote(http);
        var ex = await Assert.ThrowsAsync<TvControlException>(() => remote.SelectAsync("test-token", 3, default));
        Assert.True(remote.AuthorizationRejected);
        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungPairRequired"), ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"result\":{\"AccessToken\":\"token\"},\"id\":\"wrong\"}")]
    [InlineData("{\"result\":{\"AccessToken\":\"token\"},\"id\":\"2\"}")]
    [InlineData("{\"id\":1}")]
    [InlineData("""{"id":2,"id":1,"result":{"AccessToken":"test"}}""")]
    [InlineData("""{"result":{"AccessToken":"one","AccessToken":"two"}}""")]
    [InlineData("""{"result":{"AccessToken":"bad\ninput"}}""")]
    public async Task Malformed_success_response_is_localized_and_never_accepted(string body)
    {
        using var handler = new RawHandler(HttpStatusCode.OK, body);
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).PairAsync(default));
    }

    [Fact]
    public async Task Selects_exact_port_and_reads_it_back()
    {
        var selected = false;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "inputSourceControl") selected = true;
            return Result(r, new { inputSource = selected ? "HDMI3" : "TV" });
        });
        using var http = new HttpClient(handler);
        await Remote(http).SelectAsync("test-token", 3, default);
        Assert.Equal(new[] { "inputSourceControl", "getTVStates" }, handler.Requests.Select(r => r.GetProperty("method").GetString()));
        Assert.Equal("HDMI3", handler.Requests[0].GetProperty("params").GetProperty("inputSource").GetString());
        Assert.All(handler.Requests, r => Assert.Equal("test-token", r.GetProperty("params").GetProperty("AccessToken").GetString()));
    }

    [Fact]
    public async Task Already_reported_input_still_receives_an_explicit_same_port_command_and_readback()
    {
        using var handler = new Handler(r => Result(r, new { inputSource = "HDMI3" }));
        using var http = new HttpClient(handler);
        await Remote(http).SelectAsync("token", 3, default);
        Assert.Equal(new[] { "inputSourceControl", "getTVStates" }, handler.Requests.Select(r => r.GetProperty("method").GetString()));
        Assert.Equal("HDMI3", handler.Requests[0].GetProperty("params").GetProperty("inputSource").GetString());
    }

    [Theory]
    [InlineData(-32002)]
    [InlineData(-32003)]
    public async Task Transient_confirmation_reads_are_retried_after_the_input_command(int code)
    {
        var reads = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "getTVStates")
                return ++reads == 1 ? new { code, message = "Starting" } : Result(r, new { inputSource = "HDMI3" });
            Assert.Equal("inputSourceControl", r.GetProperty("method").GetString());
            Assert.Equal("HDMI3", r.GetProperty("params").GetProperty("inputSource").GetString());
            return Result(r, new { inputSource = "HDMI3" });
        });
        using var http = new HttpClient(handler);

        await Remote(http, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(5)).SelectAsync("test-token", 3, default);

        Assert.Equal(new[] { "inputSourceControl", "getTVStates", "getTVStates" },
            handler.Requests.Select(r => r.GetProperty("method").GetString()));
    }

    [Theory]
    [InlineData(-32002)]
    [InlineData(-32003)]
    public async Task Transient_input_setter_is_retried_and_success_still_needs_readback(int code)
    {
        var attempts = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "inputSourceControl")
                return ++attempts == 1 ? new { code, message = "Starting" } : Result(r, new { inputSource = "HDMI3" });
            return Result(r, new { inputSource = attempts >= 2 ? "HDMI3" : "TV" });
        });
        using var http = new HttpClient(handler);

        await Remote(http, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(5)).SelectAsync("test-token", 3, default);

        Assert.Equal(2, attempts);
        Assert.Equal("getTVStates", handler.Requests[^1].GetProperty("method").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Transport_warmup_during_confirmation_still_verifies_the_explicit_input_command(int failure)
    {
        var reads = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "getTVStates" && ++reads == 1)
                throw WarmupFailure(failure);
            return Result(r, new { inputSource = "HDMI3" });
        });
        using var http = new HttpClient(handler);

        await Remote(http, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(5)).SelectAsync("test-token", 3, default);

        Assert.Equal(new[] { "inputSourceControl", "getTVStates", "getTVStates" },
            handler.Requests.Select(r => r.GetProperty("method").GetString()));
        Assert.Equal("HDMI3", handler.Requests[0].GetProperty("params").GetProperty("inputSource").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Transport_warmup_during_input_command_is_retried_before_readback(int failure)
    {
        var attempts = 0;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "inputSourceControl" && ++attempts == 1)
                throw WarmupFailure(failure);
            return Result(r, new { inputSource = attempts >= 2 ? "HDMI3" : "TV" });
        });
        using var http = new HttpClient(handler);

        await Remote(http, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(5)).SelectAsync("test-token", 3, default);

        Assert.Equal(new[] { "inputSourceControl", "inputSourceControl", "getTVStates" },
            handler.Requests.Select(r => r.GetProperty("method").GetString()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task Persistent_transport_warmup_has_a_selection_deadline_and_never_claims_success(int failure, bool duringReadback)
    {
        var selected = false;
        using var handler = new Handler(r =>
        {
            var setter = r.GetProperty("method").GetString() == "inputSourceControl";
            if (duringReadback ? selected && !setter : setter) throw WarmupFailure(failure);
            if (setter) selected = true;
            return Result(r, new { inputSource = "TV" });
        });
        using var http = new HttpClient(handler);
        var remote = Remote(http, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(5));

        var ex = await Assert.ThrowsAsync<TvControlException>(() =>
            remote.SelectAsync("test-token", 3, default).WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungInputUnconfirmed", 3), ex.Message);
        Assert.Equal(duringReadback ? "getTVStates" : "inputSourceControl", ex.RpcMethod);
        Assert.Null(ex.RpcCode);
        Assert.False(remote.AuthorizationRejected);
        if (duringReadback) Assert.Single(handler.Requests, r => r.GetProperty("method").GetString() == "inputSourceControl");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Caller_cancellation_with_a_transport_failure_is_not_retried_or_replaced(int failure)
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Handler(_ =>
        {
            cancellation.Cancel();
            throw WarmupFailure(failure);
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Remote(http).SelectAsync("test-token", 3, cancellation.Token));

        Assert.Single(handler.Requests);
    }

    private static Exception WarmupFailure(int failure) => failure switch
    {
        0 => new HttpRequestException("Simulated connection reset"),
        1 => new TaskCanceledException("Simulated per-call timeout"),
        _ => new HttpIOException(HttpRequestError.ResponseEnded, "Simulated truncated response")
    };

    [Fact]
    public async Task Unsupported_input_setter_fails_without_retry_and_keeps_safe_diagnostics()
    {
        using var handler = new Handler(r => r.GetProperty("method").GetString() == "getTVStates"
            ? Result(r, new { inputSource = "TV" }) : new { code = -32601, message = "Not supported" });
        using var http = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<TvControlException>(() => Remote(http).SelectAsync("test-token", 3, default));

        Assert.Equal("inputSourceControl", ex.RpcMethod);
        Assert.Equal(-32601, ex.RpcCode);
        Assert.Single(handler.Requests);
        Assert.DoesNotContain("test-token", ex.Message);
    }

    [Theory]
    [InlineData(-32010)]
    [InlineData(-32700)]
    public async Task Authorization_rejection_during_input_command_never_retries_or_reads_confirmation(int code)
    {
        using var handler = new Handler(_ => new { code, message = "Rejected" });
        using var http = new HttpClient(handler);
        var remote = Remote(http);

        var ex = await Assert.ThrowsAsync<TvControlException>(() => remote.SelectAsync("test-token", 3, default));

        Assert.True(remote.AuthorizationRejected);
        Assert.Equal("inputSourceControl", ex.RpcMethod);
        Assert.Equal(code, ex.RpcCode);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"id\":999,\"result\":{\"inputSource\":\"HDMI3\"}}")]
    [InlineData("{\"id\":999,\"error\":{\"code\":-32002}}")]
    public async Task Malformed_or_mismatched_input_response_is_never_retried_or_bypassed(string body)
    {
        using var handler = new RawHandler(HttpStatusCode.OK, body);
        using var http = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<TvControlException>(() => Remote(http).SelectAsync("test-token", 3, default));

        Assert.Equal("inputSourceControl", ex.RpcMethod);
        Assert.Null(ex.RpcCode);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(-32002)]
    [InlineData(-32003)]
    public async Task Persistent_boot_errors_stop_at_the_selection_deadline_without_claiming_success(int code)
    {
        using var handler = new Handler(_ => new { code, message = "Still starting" });
        using var http = new HttpClient(handler);
        var remote = Remote(http, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(5));

        var ex = await Assert.ThrowsAsync<TvControlException>(() =>
            remote.SelectAsync("test-token", 3, default).WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungInputUnconfirmed", 3), ex.Message);
        Assert.Equal(code, ex.RpcCode);
        Assert.False(remote.AuthorizationRejected);
    }

    [Fact]
    public async Task Caller_cancellation_during_selection_propagates_and_stops_commands()
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "inputSourceControl") cancellation.Cancel();
            return Result(r, new { inputSource = "TV" });
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Remote(http).SelectAsync("test-token", 3, cancellation.Token));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Standby_tv_with_stored_hdmi_input_must_wake_before_input_is_read()
    {
        var powerReads = 0;
        var powerRequested = false;
        var panelOn = false;
        using var handler = new Handler(r =>
        {
            var method = r.GetProperty("method").GetString();
            if (method == "powerControl")
            {
                if (r.GetProperty("params").TryGetProperty("power", out var requested))
                {
                    Assert.Equal("powerOn", requested.GetString());
                    powerRequested = true;
                    // Acceptance is not proof the physical panel has finished waking.
                    return Result(r, new { power = "powerOn" });
                }
                powerReads++;
                panelOn = powerRequested && powerReads >= 3;
                return Result(r, new { power = panelOn ? "powerOn" : "powerOff" });
            }
            Assert.Contains(method, new[] { "inputSourceControl", "getTVStates" });
            Assert.True(panelOn, "A stored HDMI3 value must not bypass panel power verification.");
            return Result(r, new { inputSource = "HDMI3" });
        });
        using var http = new HttpClient(handler);

        await Remote(http).TurnOnAndSelectAsync("test-token", 3, default);

        Assert.True(powerRequested);
        Assert.True(powerReads >= 3);
        Assert.Single(handler.Requests, r => r.GetProperty("method").GetString() == "getTVStates");
        Assert.All(handler.Requests, r => Assert.Equal("test-token", r.GetProperty("params").GetProperty("AccessToken").GetString()));
        AssertSafePowerCommands(handler.Requests);
    }

    [Fact]
    public async Task Hdmi_detector_waits_until_power_is_confirmed_and_receives_callers_token()
    {
        using var cancellation = new CancellationTokenSource();
        var powerRequested = false;
        var poweredReads = 0;
        var panelOn = false;
        var detected = false;
        using var handler = new Handler(r =>
        {
            if (r.GetProperty("method").GetString() == "powerControl")
            {
                if (r.GetProperty("params").TryGetProperty("power", out _))
                {
                    powerRequested = true;
                    return Result(r, new { power = "powerOn" });
                }
                panelOn = powerRequested && ++poweredReads >= 2;
                return Result(r, new { power = panelOn ? "powerOn" : "powerOff" });
            }
            Assert.True(detected, "Source selection must use the HDMI port discovered after wake-up.");
            return Result(r, new { inputSource = "HDMI3" });
        });
        using var http = new HttpClient(handler);

        var input = await Remote(http).TurnOnAndSelectAsync("test-token", ct =>
        {
            Assert.True(panelOn, "A TV absent from Windows in standby must be powered on before EDID is queried.");
            Assert.Equal(cancellation.Token, ct);
            detected = true;
            return Task.FromResult(3);
        }, cancellation.Token);

        Assert.True(detected);
        Assert.Equal(3, input);
        Assert.Single(handler.Requests, r => r.GetProperty("method").GetString() == "getTVStates");
        AssertSafePowerCommands(handler.Requests);
    }

    [Fact]
    public async Task Rejected_power_on_never_queries_the_hdmi_detector()
    {
        var detected = false;
        using var handler = new Handler(r =>
        {
            Assert.Equal("powerControl", r.GetProperty("method").GetString());
            return r.GetProperty("params").TryGetProperty("power", out _)
                ? new { code = -32002, message = "Power command failed" }
                : Result(r, new { power = "powerOff" });
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).TurnOnAndSelectAsync("test-token", _ =>
        {
            detected = true;
            return Task.FromResult(3);
        }, default));

        Assert.False(detected);
        AssertSafePowerCommands(handler.Requests);
    }

    [Fact]
    public async Task Already_on_tv_does_not_receive_a_power_setter()
    {
        using var handler = new Handler(r => r.GetProperty("method").GetString() switch
        {
            "powerControl" => Result(r, new { power = "powerOn" }),
            "inputSourceControl" or "getTVStates" => Result(r, new { inputSource = "HDMI3" }),
            _ => throw new InvalidOperationException("Unexpected command for an already ready TV.")
        });
        using var http = new HttpClient(handler);

        await Remote(http).TurnOnAndSelectAsync("token", 3, default);

        Assert.DoesNotContain(handler.Requests, r => r.GetProperty("params").TryGetProperty("power", out _));
        Assert.Contains(handler.Requests, r => r.GetProperty("method").GetString() == "getTVStates");
        AssertSafePowerCommands(handler.Requests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Power_read_resumes_after_transport_loss_without_repeating_the_power_command(int failure)
    {
        var reads = 0;
        var writes = 0;
        using var handler = new Handler(r =>
        {
            Assert.Equal("powerControl", r.GetProperty("method").GetString());
            if (r.GetProperty("params").TryGetProperty("power", out _))
            {
                writes++;
                throw WarmupFailure(failure);
            }
            return ++reads switch
            {
                1 or 3 => throw WarmupFailure(failure),
                2 or 4 => Result(r, new { power = "powerOff" }),
                _ => Result(r, new { power = "powerOn" })
            };
        });
        using var http = new HttpClient(handler);
        await Remote(http, retryDelay: TimeSpan.FromMilliseconds(5)).PowerOnAsync("test-token", default);
        Assert.Equal(1, writes);
        Assert.Equal(5, reads);
        AssertSafePowerCommands(handler.Requests);
    }

    [Theory]
    [InlineData(-32002)]
    [InlineData(-32003)]
    public async Task A_busy_power_query_is_retried_without_toggling_an_already_on_panel(int code)
    {
        var calls = 0;
        using var handler = new Handler(r => ++calls == 1 ? new { code } : Result(r, new { power = "powerOn" }));
        using var http = new HttpClient(handler);
        await Remote(http, retryDelay: TimeSpan.FromMilliseconds(5)).PowerOnAsync("test-token", default);
        Assert.Equal(2, calls);
        Assert.DoesNotContain(handler.Requests, r => r.GetProperty("params").TryGetProperty("power", out _));
    }

    [Fact]
    public async Task Power_transport_deadline_never_reaches_input_detection()
    {
        using var handler = new Handler(_ => throw WarmupFailure(0));
        using var http = new HttpClient(handler);
        var remote = new SamsungIpControl(http, SamsungIpControl.Endpoint("192.168.1.50"),
            retryDelay: TimeSpan.FromMilliseconds(5), powerTimeout: TimeSpan.FromMilliseconds(150));
        var ex = await Assert.ThrowsAsync<TvControlException>(() => remote.TurnOnAndSelectAsync(
            "test-token", _ => throw new InvalidOperationException("unexpected input"), default));
        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungPowerUnconfirmed"), ex.Message);
        Assert.All(handler.Requests, r => Assert.Equal("powerControl", r.GetProperty("method").GetString()));
    }

    [Fact]
    public async Task A_cancelled_power_request_does_not_retry_after_transport_failure()
    {
        using var stop = new CancellationTokenSource();
        using var handler = new Handler(_ => { stop.Cancel(); throw WarmupFailure(0); });
        using var http = new HttpClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Remote(http).PowerOnAsync("test-token", stop.Token));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Rejected_power_on_blocks_all_input_requests()
    {
        using var handler = new Handler(r =>
        {
            Assert.Equal("powerControl", r.GetProperty("method").GetString());
            return r.GetProperty("params").TryGetProperty("power", out _)
                ? new { code = -32002, message = "Power command failed" }
                : Result(r, new { power = "powerOff" });
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).TurnOnAndSelectAsync("token", 3, default));

        Assert.Contains(handler.Requests, r => r.GetProperty("params").TryGetProperty("power", out _));
        Assert.DoesNotContain(handler.Requests, r => r.GetProperty("method").GetString() is "getTVStates" or "inputSourceControl");
        AssertSafePowerCommands(handler.Requests);
    }

    [Fact]
    public async Task Cancellation_while_panel_remains_off_blocks_all_input_requests()
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Handler(r =>
        {
            Assert.Equal("powerControl", r.GetProperty("method").GetString());
            if (r.GetProperty("params").TryGetProperty("power", out _))
            {
                cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
                return Result(r, new { power = "powerOn" });
            }
            return Result(r, new { power = "powerOff" });
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Remote(http).TurnOnAndSelectAsync("token", 3, cancellation.Token));

        Assert.Contains(handler.Requests, r => r.GetProperty("params").TryGetProperty("power", out _));
        Assert.DoesNotContain(handler.Requests, r => r.GetProperty("method").GetString() is "getTVStates" or "inputSourceControl");
        AssertSafePowerCommands(handler.Requests);
    }

    private static void AssertSafePowerCommands(IEnumerable<JsonElement> requests)
    {
        foreach (var request in requests)
        {
            Assert.Contains(request.GetProperty("method").GetString(), new[] { "powerControl", "getTVStates", "inputSourceControl" });
            if (request.GetProperty("params").TryGetProperty("power", out var value))
                Assert.Equal("powerOn", value.GetString());
        }
    }

    [Theory]
    [InlineData(-32601)]
    [InlineData(-32010)]
    [InlineData(-32001)]
    [InlineData(-32000)]
    public async Task Non_transient_tv_error_never_becomes_success(int code)
    {
        using var handler = new Handler(r => new { id = r.GetProperty("id").GetInt32(), error = new { code } });
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).SelectAsync("token", 3, default));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Unchanged_input_after_set_is_failure()
    {
        using var handler = new Handler(r => Result(r, new { inputSource = "TV" }));
        using var http = new HttpClient(handler);
        var ex = await Assert.ThrowsAsync<TvControlException>(() =>
            Remote(http, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(5)).SelectAsync("token", 3, default));
        Assert.Equal(ConsoleMode.Services.LocalizationService.Get("TvSamsungInputUnconfirmed", 3), ex.Message);
    }

    [Fact]
    public async Task Mismatched_response_is_rejected()
    {
        using var handler = new Handler(_ => new { id = 999, result = new { AccessToken = "token" } });
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).PairAsync(default));
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("192.168.1.5:8002")]
    [InlineData("127.0.0.1")]
    [InlineData("255.255.255.255")]
    public void Endpoint_is_an_explicit_unicast_ipv4_address(string host) =>
        Assert.Throws<TvControlException>(() => SamsungIpControl.Endpoint(host));
}
