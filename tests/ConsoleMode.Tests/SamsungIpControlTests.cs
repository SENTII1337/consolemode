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
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    private static object Result(JsonElement request, object value) => new { id = request.GetProperty("id").GetInt32(), result = value };
    private static SamsungIpControl Remote(HttpClient http) => new(http, SamsungIpControl.Endpoint("192.168.1.50"));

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
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public async Task Firmware_can_confirm_input_without_id()
    {
        using var handler = new Handler(_ => new { result = new { inputSource = "HDMI3" } });
        using var http = new HttpClient(handler);
        await Remote(http).SelectAsync("test-token", 3, default);
        Assert.Single(handler.Requests);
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
        Assert.Equal(new[] { "getTVStates", "inputSourceControl", "getTVStates" }, handler.Requests.Select(r => r.GetProperty("method").GetString()));
        Assert.Equal("HDMI3", handler.Requests[1].GetProperty("params").GetProperty("inputSource").GetString());
        Assert.All(handler.Requests, r => Assert.Equal("test-token", r.GetProperty("params").GetProperty("AccessToken").GetString()));
    }

    [Fact]
    public async Task Already_selected_input_is_not_changed()
    {
        using var handler = new Handler(r => Result(r, new { inputSource = "HDMI3" }));
        using var http = new HttpClient(handler);
        await Remote(http).SelectAsync("token", 3, default);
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
            Assert.Equal("getTVStates", method);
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
            "getTVStates" => Result(r, new { inputSource = "HDMI3" }),
            _ => throw new InvalidOperationException("Unexpected command for an already ready TV.")
        });
        using var http = new HttpClient(handler);

        await Remote(http).TurnOnAndSelectAsync("token", 3, default);

        Assert.DoesNotContain(handler.Requests, r => r.GetProperty("params").TryGetProperty("power", out _));
        Assert.Contains(handler.Requests, r => r.GetProperty("method").GetString() == "getTVStates");
        AssertSafePowerCommands(handler.Requests);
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
    [InlineData(-32002)]
    public async Task Tv_error_never_becomes_success(int code)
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
        await Assert.ThrowsAsync<TvControlException>(() => Remote(http).SelectAsync("token", 3, default));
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
