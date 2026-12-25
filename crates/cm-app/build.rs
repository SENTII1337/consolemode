//! Checks the texts, gives the program its icon and version, and passes on the optional RTSS helper when
//! it is there.

use std::{collections::BTreeMap, path::Path};

const LANGUAGES: [&str; 7] = ["en-US", "pl-PL", "pt-BR", "es-ES", "de-DE", "fr-FR", "ru-RU"];

fn main() {
    println!("cargo::rerun-if-changed=assets/icon.ico");
    check_texts();
    pass_on_helper();
    if std::env::var_os("CARGO_CFG_WINDOWS").is_none() {
        return;
    }
    let version = std::env::var("CARGO_PKG_VERSION").unwrap_or_default();
    let mut resource = winresource::WindowsResource::new();
    resource
        .set_icon("assets/icon.ico")
        .set("ProductName", "Console Mode")
        .set("FileDescription", "Console Mode")
        .set("InternalName", "ConsoleMode")
        .set("OriginalFilename", "ConsoleMode.exe")
        .set("CompanyName", "Console Mode contributors")
        .set("LegalCopyright", "AGPL-3.0-only")
        .set("ProductVersion", &version);
    if let Err(problem) = resource.compile() {
        println!("cargo::warning=the program has no icon: {problem}");
    }
}

/// Every language has every text, with the same placeholders. Anything else stops the build.
fn check_texts() {
    println!("cargo::rerun-if-changed=locales");
    let read = |code: &str| -> BTreeMap<String, String> {
        let file = format!("locales/{code}.json");
        let text = std::fs::read_to_string(&file).unwrap_or_else(|problem| panic!("{file}: {problem}"));
        serde_json::from_str(&text).unwrap_or_else(|problem| panic!("{file}: {problem}"))
    };
    let english = read(LANGUAGES[0]);
    let mut problems = Vec::new();
    for code in &LANGUAGES[1..] {
        let texts = read(code);
        for (key, text) in &english {
            match texts.get(key) {
                None => problems.push(format!("{code}: {key} is missing")),
                Some(translated) if placeholders(translated) != placeholders(text) => {
                    problems.push(format!("{code}: {key} has other placeholders"))
                }
                Some(_) => {}
            }
        }
        problems.extend(texts.keys().filter(|key| !english.contains_key(*key)).map(|key| format!("{code}: {key} isn't in English")));
    }
    assert!(problems.is_empty(), "the texts don't match:\n{}", problems.join("\n"));
}

fn placeholders(text: &str) -> Vec<&str> {
    let mut found: Vec<&str> = (0..text.len())
        .filter_map(|at| text.get(at..at + 3))
        .filter(|part| part.starts_with('{') && part.ends_with('}') && part.as_bytes()[1].is_ascii_digit())
        .collect();
    found.sort_unstable();
    found.dedup();
    found
}

/// `build/Get-RtssCli.ps1` downloads and checks it. Without it, frame limits need the user's own copy.
fn pass_on_helper() {
    let root = std::env::var("CARGO_MANIFEST_DIR").unwrap_or_default();
    let file = Path::new(&root).join("../../ConsoleMode_Data/tools/rtss-cli.exe");
    println!("cargo::rerun-if-changed={}", file.display());
    if file.is_file() {
        println!("cargo::rustc-cfg=rtss_cli");
        println!("cargo::rustc-env=RTSS_CLI={}", file.display());
    }
}
