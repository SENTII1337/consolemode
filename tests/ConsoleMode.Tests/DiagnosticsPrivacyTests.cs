using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class DiagnosticsPrivacyTests
{
    [Theory]
    [InlineData("""{"AccessToken":"tv-secret","input":"HDMI3"}""", """{"AccessToken":"[redacted]","input":"HDMI3"}""")]
    [InlineData("""{"client-key":"tv key with spaces"}""", """{"client-key":"[redacted]"}""")]
    [InlineData("clientSecret='multiple words' next", "clientSecret='[redacted]' next")]
    [InlineData("refresh_token=part.1-2&ok=true", "refresh_token=[redacted]&ok=true")]
    [InlineData("samsungToken=unsafe", "samsungToken=[redacted]")]
    [InlineData("authorization: Basic not-public\r\nnext", "authorization: [redacted]\r\nnext")]
    [InlineData("""api_key="quoted \"secret\" end" tail""", """api_key="[redacted]" tail""")]
    [InlineData("privateKey=\"unterminated secret", "privateKey=\"[redacted]\"")]
    [InlineData("other=unchanged", "other=unchanged")]
    [InlineData("DPAPI:YWJjZA==", "dpapi:[redacted]")]
    [InlineData("password=one;token=two", "password=[redacted];token=[redacted]")]
    [InlineData("PASswD=private", "PASswD=[redacted]")]
    [InlineData("AUTH_key=private", "AUTH_key=[redacted]")]
    [InlineData("Session-token=private", "Session-token=[redacted]")]
    [InlineData("idToken=private", "idToken=[redacted]")]
    [InlineData("api\u212Aey=private", "api\u212Aey=[redacted]")]
    [InlineData(@"c:\DOCUMENTS AND SETTINGS\example\app\config", @"c:\DOCUMENTS AND SETTINGS\…\app\config")]
    [InlineData("token=opaque\n-----begin private key-----\nopaque\n-----end private key-----\nAUTHORIZATION: Basic other",
        "token=[redacted]\n[redacted key]\nAUTHORIZATION: [redacted]")]
    public void Protects_TV_and_authorization_values_without_losing_adjacent_fields(string input, string expected) =>
        Assert.Equal(expected, DiagnosticsReport.Redact(input));

    [Theory]
    [InlineData(@"C:\Users\O'Brien\Desktop\Project secret\private.exe", @"C:\Users\…\Desktop\[redacted]")]
    [InlineData(@"D:\Users\Zofia\OneDrive - Business\Docs\private.docx", @"D:\Users\…\OneDrive\[redacted]")]
    [InlineData(@"C:/Users/test/Downloads/personal file", @"C:/Users/…/Downloads/[redacted]")]
    [InlineData(@"C:\Users\O'Brien\AppData\Local\Steam", @"C:\Users\…\AppData\Local\Steam")]
    [InlineData(@"Aplicativo personalizado: adicionado D:\Private project\game.exe", "Aplicativo personalizado: adicionado [redacted]")]
    [InlineData(@"Aplicativo personalizado: removido \\server\alice\file.exe", "Aplicativo personalizado: removido [redacted]")]
    [InlineData(@"Start: aplicativo personalizado E:\Secret\app.exe, acompanhando o processo app", "Start: aplicativo personalizado [redacted]")]
    [InlineData(@"Atalho criado: E:\My folder\app.lnk", "Atalho criado: [redacted]")]
    [InlineData(@"Início: ícone de ""D:\My app\game.exe"": error", "Início: ícone de [redacted]")]
    [InlineData("Atalho criado: -----BEGIN PRIVATE KEY-----\nbody", "Atalho criado: [redacted]")]
    public void Hides_personal_subfolders_and_legacy_custom_program_paths(string value, string expected)
    {
        Assert.Equal(expected, DiagnosticsReport.Redact(value));
        Assert.Equal(expected, DiagnosticsReport.Redact(expected));
    }

    [Fact]
    public void Normal_startup_events_pass_through_without_rebuilding_the_line()
    {
        const string input = "2026-12-16 12:20:56.123  Início: ação=bandeja, instalado=False, rtss-cli=True";
        Assert.Same(input, DiagnosticsReport.Redact(input));
    }

    [Fact]
    public void Old_startup_arguments_do_not_reappear_in_copied_diagnostics()
    {
        var report = DiagnosticsReport.Format(new DiagnosticsData
        {
            Log = [@"Startup: exe=C:\Users\Name\Apps\Console Mode.exe, args=consolemode://menu?opaque=not-for-sharing, rtss-cli=true", "next"]
        });
        Assert.DoesNotContain("not-for-sharing", report);
        Assert.DoesNotContain("Name", report);
        Assert.Contains("args=[redacted]", report);
        Assert.Contains("next", report);
    }

    [Fact]
    public void A_log_tail_starting_in_the_middle_of_a_key_drops_its_body_but_keeps_hardware()
    {
        var log = new List<string> { "-----BEGIN PRIVATE KEY-----" };
        log.AddRange(Enumerable.Repeat("opaque-private-key-line", DiagnosticsReport.LogLines + 20));
        log.Add("-----END PRIVATE KEY-----");
        log.Add("normal event");
        var report = DiagnosticsReport.Format(new DiagnosticsData
        {
            System = new("1.2.3", "stable", "Windows", "runtime"),
            Log = log
        });
        Assert.DoesNotContain("opaque-private-key-line", report);
        Assert.Contains("[redacted key]", report);
        Assert.Contains("normal event", report);
        Assert.Contains("== Log (last 50 lines) ==", report);
        Assert.Contains("Version: 1.2.3", report);
    }

    [Fact]
    public void An_unterminated_key_does_not_leak_the_rest_of_the_log()
    {
        var text = DiagnosticsReport.Redact("prefix\n-----BEGIN OPENSSH PRIVATE KEY-----\nmaterial-here");
        Assert.Equal("prefix\n[redacted key]", text);
    }

    [Fact]
    public void A_cut_off_quoted_value_cannot_consume_the_following_line()
    {
        var text = "AccessToken=\"" + new string('s', 64 * 1024) + "\nnext";
        Assert.Equal("AccessToken=\"[redacted]\"\nnext", DiagnosticsReport.Redact(text));
    }
}
