using System.Text;
using System.Text.RegularExpressions;

namespace ConsoleMode.Services;

public sealed record DiagnosticsSystem(string AppVersion, string Channel, string Windows, string Runtime);

/// <param name="Mode">"3840 × 2160 @ 120 Hz", or empty when unknown.</param>
/// <param name="Hdr">"on" | "off" | "unsupported" | "" (unknown).</param>
public sealed record DiagnosticsDisplay(string Name, string Mode, string Hdr, bool IsActive, bool IsPrimary, bool IsFocus, bool IsHidden);

public sealed record DiagnosticsAudio(string Name, bool IsDefault, bool IsConfigured);

/// <summary>
/// One connected controller. <paramref name="Detail"/> is free text printed after the type
/// (e.g. a battery level); the collector leaves it empty for now.
/// </summary>
public sealed record DiagnosticsController(string Name, string Type, string? Detail = null);

/// <param name="Path">Null when the program wasn't found.</param>
public sealed record DiagnosticsApp(string Name, string? Path, string? Version = null);

/// <summary>Everything the report shows. A null section is one that failed to load ("unavailable").</summary>
public sealed class DiagnosticsData
{
    public DiagnosticsSystem? System { get; init; }
    public IReadOnlyList<DiagnosticsDisplay>? Displays { get; init; }
    public IReadOnlyList<DiagnosticsAudio>? Audio { get; init; }
    public IReadOnlyList<DiagnosticsController>? Controllers { get; init; }
    public IReadOnlyList<DiagnosticsApp>? Apps { get; init; }
    public string? FullscreenMode { get; init; }
    public IReadOnlyList<string>? Log { get; init; }
}

/// <summary>
/// Settings → Diagnostics: the plain-text report users paste into an issue. English on purpose
/// (it's read by whoever answers the issue), and redacted: no user name in paths, no secrets.
/// </summary>
public static class DiagnosticsReport
{
    public const string Unavailable = "unavailable";
    public const int LogLines = 50;

    public static string Format(DiagnosticsData data)
    {
        var sb = new StringBuilder();

        Section(sb, "Console Mode", data.System is null ? null : [
            $"Version: {data.System.AppVersion} ({data.System.Channel})",
            $"Windows: {data.System.Windows}",
            $".NET: {data.System.Runtime}"
        ]);

        Section(sb, "Displays", data.Displays?.Select(d =>
        {
            var tags = new List<string>();
            if (d.IsFocus) tags.Add("game screen");
            if (d.IsHidden) tags.Add("hidden in console mode");
            if (d.IsPrimary) tags.Add("primary");
            if (!d.IsActive) tags.Add("off");
            var mode = d.Mode.Length > 0 ? d.Mode : "mode unknown";
            var hdr = d.Hdr.Length > 0 ? $", HDR {d.Hdr}" : "";
            var tagText = tags.Count > 0 ? $" [{string.Join(", ", tags)}]" : "";
            return $"- {d.Name}: {mode}{hdr}{tagText}";
        }));

        Section(sb, "Audio outputs", data.Audio?.Select(a =>
        {
            var tags = new List<string>();
            if (a.IsDefault) tags.Add("Windows default");
            if (a.IsConfigured) tags.Add("chosen in Console Mode");
            return $"- {a.Name}{(tags.Count > 0 ? $" [{string.Join(", ", tags)}]" : "")}";
        }));

        Section(sb, "Controllers", data.Controllers?.Select(c =>
            $"- {c.Name}: {c.Type}{(string.IsNullOrWhiteSpace(c.Detail) ? "" : $", {c.Detail}")}"));

        IEnumerable<string>? apps = data.Apps?.Select(a =>
            a.Path is null ? $"- {a.Name}: not found"
            : $"- {a.Name}: {a.Path}{(string.IsNullOrWhiteSpace(a.Version) ? "" : $" ({a.Version})")}");
        if (apps is not null && !string.IsNullOrEmpty(data.FullscreenMode))
            apps = apps.Prepend($"Launches: {data.FullscreenMode}");
        Section(sb, "Programs", apps);

        // Keep a cut-off log entry from swallowing the hardware sections above it.
        var report = Redact(sb.ToString().TrimEnd());
        sb.Clear();
        var log = data.Log is { Count: > 0 }
            ? new[] { Redact(string.Join(Environment.NewLine, data.Log.TakeLast(LogLines))) }
            : data.Log;
        Section(sb, $"Log (last {LogLines} lines)", log);
        return report + Environment.NewLine + Environment.NewLine + sb.ToString().TrimEnd() + Environment.NewLine;
    }

    private static void Section(StringBuilder sb, string title, IEnumerable<string>? lines)
    {
        if (sb.Length > 0) sb.AppendLine();
        sb.AppendLine($"== {title} ==");
        if (lines is null)
        {
            sb.AppendLine(Unavailable);
            return;
        }
        var any = false;
        foreach (var line in lines)
        {
            sb.AppendLine(line);
            any = true;
        }
        if (!any) sb.AppendLine("(none)");
    }

    // Values come from log files and external programs. Keep the expressions linear even
    // for malformed inputs, and treat field names the same under every Windows locale.
    private const RegexOptions MatchOptions = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
    // The first log write happens during startup, including in the tray.
    // Build a matching automaton only when its required literal occurs.
    private static Lazy<Regex> Pattern(string text, RegexOptions extra = RegexOptions.None) =>
        new(() => new Regex(text, MatchOptions | extra));
    private static readonly Lazy<Regex> UserPath = Pattern(@"\b([a-z]:[\\/]+(?:users|documents and settings)[\\/]+)[^\\/\r\n""]+");
    private static readonly Lazy<Regex> PersonalFile = Pattern(
        @"(\b[a-z]:[\\/]+(?:users|documents and settings)[\\/]+…[\\/]+(?:desktop|documents|downloads|pictures|music|videos|saved games|onedrive))(?: - [^\\/\r\n""]+)?([\\/]+)[^\r\n""]+");
    private static readonly Lazy<Regex> LegacyApp = Pattern(
        @"((?:Aplicativo personalizado: (?:adicionado|removido)|Start: aplicativo personalizado|Atalho criado:|Início: ícone de) )[^\r\n]+");
    private static readonly Lazy<Regex> Pem = Pattern(@"-----BEGIN [A-Z0-9 -]+-----.*?(-----END [A-Z0-9 -]+-----|\z)", RegexOptions.Singleline);
    private static readonly Lazy<Regex> PemEnd = Pattern(@"-----END [A-Z0-9 -]+-----");
    private static readonly Lazy<Regex> Dpapi = Pattern(SecretPrefix + @"[A-Za-z0-9+/=]+");
    private static readonly Lazy<Regex> LegacyArguments = Pattern(@"(Startup: exe=[^\r\n]*?, args=)[^\r\n]*");
    private static readonly Lazy<Regex> LegacyWindowTitle = Pattern(@"(Janelas: (?:trocar para|fechar) )""[^\r\n]*");
    private static readonly Lazy<Regex> Authorization = Pattern(@"(\bauthorization[ \t]*:[ \t]*)[^\r\n]+");
    private static readonly Lazy<Regex> NamedSecret = Pattern(
        """(\b(?:(?:(?:access|refresh|auth|pairing|samsung|session|id)[_-]?)?token|password|passwd|(?:client[_-]?)?secret|(?:api|private|pairing|auth|client)[_-]?key|authorization)["']?[ \t]*[:=][ \t]*)(?:"(?:\\[^\r\n]|[^"\\\r\n])*"?|'(?:\\[^\r\n]|[^'\\\r\n])*'?|(?:(?:bearer|basic)[ \t]+)?[^\s"',;&]+)""",
        RegexOptions.None);

    // SecretProtector.Prefix, repeated so this file stays free of DPAPI (and testable anywhere).
    private const string SecretPrefix = "dpapi:";

    /// <summary>Hides the Windows user name in profile paths and known key and token formats.</summary>
    public static string Redact(string text)
    {
        bool Has(string marker) => text.Contains(marker, StringComparison.OrdinalIgnoreCase);
        if (Has("-----BEGIN ")) text = Pem.Value.Replace(text, "[redacted key]");
        // A log tail may start partway through a key, without its BEGIN marker.
        if (Has("-----END ") && PemEnd.Value.Match(text) is { Success: true } end)
            text = "[redacted key]" + text[(end.Index + end.Length)..];
        if (Has("Startup: exe=")) text = LegacyArguments.Value.Replace(text, "$1[redacted]");
        if (Has("Janelas: ")) text = LegacyWindowTitle.Value.Replace(text, "$1[redacted]");
        if (Has("aplicativo personalizado") || Has("Atalho criado:") || Has("Início: ícone de"))
            text = LegacyApp.Value.Replace(text, "$1[redacted]");
        if (Has(SecretPrefix)) text = Dpapi.Value.Replace(text, SecretPrefix + "[redacted]");
        var auth = Has("authorization");
        if (auth) text = Authorization.Value.Replace(text, "$1[redacted]");
        // Invariant regex case folding also accepts the Kelvin sign for K.
        if (auth || Has("token") || Has("passw") || Has("secret") || Has("key") || text.Contains('\u212A'))
            text = NamedSecret.Value.Replace(text, RedactValue);
        if (!Has("users") && !Has("documents and settings")) return text;
        text = UserPath.Value.Replace(text, "$1…");
        return text.Contains('…') ? PersonalFile.Value.Replace(text, "$1$2[redacted]") : text;

        static string RedactValue(Match match)
        {
            var prefix = match.Groups[1].Value;
            var first = match.ValueSpan[prefix.Length];
            return first is '"' or '\'' ? $"{prefix}{first}[redacted]{first}" : prefix + "[redacted]";
        }
    }
}
