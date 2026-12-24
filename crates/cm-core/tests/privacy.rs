//! What the log and the report for an issue never show.

use std::borrow::Cow;

use cm_core::diagnostics::{self, LOG_LINES, Report, SystemInfo, redact};

#[test]
fn keys_and_tokens_are_hidden_and_what_is_beside_them_stays() {
    for (text, shown) in [
        (r#"{"AccessToken":"tv-secret","input":"HDMI3"}"#, r#"{"AccessToken":"[redacted]","input":"HDMI3"}"#),
        (r#"{"client-key":"tv key with spaces"}"#, r#"{"client-key":"[redacted]"}"#),
        ("clientSecret='multiple words' next", "clientSecret='[redacted]' next"),
        ("refresh_token=part.1-2&ok=true", "refresh_token=[redacted]&ok=true"),
        ("samsungToken=unsafe", "samsungToken=[redacted]"),
        ("authorization: Basic not-public\r\nnext", "authorization: [redacted]\r\nnext"),
        (r#"api_key="quoted \"secret\" end" tail"#, r#"api_key="[redacted]" tail"#),
        ("privateKey=\"unterminated secret", "privateKey=\"[redacted]\""),
        ("token: Bearer abc.def next", "token: [redacted] next"),
        ("DPAPI:YWJjZA==", "dpapi:[redacted]"),
        ("password=one;token=two", "password=[redacted];token=[redacted]"),
        ("PASswD=private", "PASswD=[redacted]"),
        ("Session-token=private", "Session-token=[redacted]"),
        ("api\u{212A}ey=private", "api\u{212A}ey=[redacted]"),
        ("prefix\n-----BEGIN OPENSSH PRIVATE KEY-----\nmaterial-here", "prefix\n[redacted key]"),
        (
            "token=opaque\n-----begin private key-----\nopaque\n-----end private key-----\nAUTHORIZATION: Basic other",
            "token=[redacted]\n[redacted key]\nAUTHORIZATION: [redacted]",
        ),
    ] {
        assert_eq!(redact(text), shown);
        assert_eq!(redact(shown), shown, "twice is no different");
    }
}

#[test]
fn a_value_that_was_cut_off_ends_with_its_line() {
    let text = format!("AccessToken=\"{}\nnext", "s".repeat(64 * 1024));
    assert_eq!(redact(&text), "AccessToken=\"[redacted]\"\nnext");
}

#[test]
fn names_and_personal_files_are_hidden() {
    for (text, shown) in [
        (r"C:\Users\O'Brien\Desktop\Project secret\private.exe", r"C:\Users\…\Desktop\[redacted]"),
        (r"D:\Users\Zofia\OneDrive - Business\Docs\private.docx", r"D:\Users\…\OneDrive\[redacted]"),
        ("C:/Users/test/Downloads/personal file", "C:/Users/…/Downloads/[redacted]"),
        (r"C:\Users\O'Brien\AppData\Local\Steam", r"C:\Users\…\AppData\Local\Steam"),
        (r"c:\DOCUMENTS AND SETTINGS\example\app\config", r"c:\DOCUMENTS AND SETTINGS\…\app\config"),
        // 1.x wrote these
        (r"Aplicativo personalizado: adicionado D:\Private project\game.exe", "Aplicativo personalizado: adicionado [redacted]"),
        (r"Start: aplicativo personalizado E:\Secret\app.exe, acompanhando o processo app", "Start: aplicativo personalizado [redacted]"),
        (r"Atalho criado: E:\My folder\app.lnk", "Atalho criado: [redacted]"),
        (r#"Início: ícone de "D:\My app\game.exe": error"#, "Início: ícone de [redacted]"),
        ("Janelas: trocar para \"Private chat\"", "Janelas: trocar para [redacted]"),
    ] {
        assert_eq!(redact(text), shown);
        assert_eq!(redact(shown), shown, "twice is no different");
    }
}

#[test]
fn an_ordinary_line_is_passed_on_untouched() {
    let line = "2026-12-16 12:20:56.123  Início: ação=bandeja, instalado=False, rtss-cli=True";
    assert!(matches!(redact(line), Cow::Borrowed(_)));
    assert_eq!(redact("other=unchanged"), "other=unchanged");
}

#[test]
fn a_log_that_starts_inside_a_key_does_not_take_the_report_with_it() {
    let mut log = vec!["-----BEGIN PRIVATE KEY-----".to_string()];
    log.extend(vec!["opaque-private-key-line".to_string(); LOG_LINES + 20]);
    log.extend([
        "-----END PRIVATE KEY-----".to_string(),
        r"Startup: exe=C:\Users\Name\Apps\Console Mode.exe, args=consolemode://menu?opaque=not-for-sharing, rtss-cli=true".to_string(),
        "normal event".to_string(),
    ]);
    let report = diagnostics::format(&Report {
        system: Some(SystemInfo { app_version: "1.2.3".into(), ..SystemInfo::default() }),
        log: Some(log),
        ..Report::default()
    });
    for hidden in ["opaque-private-key-line", "not-for-sharing", "Name"] {
        assert!(!report.contains(hidden), "{report}");
    }
    for shown in ["Version: 1.2.3", "[redacted key]", "args=[redacted]", "normal event", "== Log (last 50 lines) ==", "unavailable"] {
        assert!(report.contains(shown), "{shown}: {report}");
    }
}
