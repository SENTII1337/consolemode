//! Which release is offered, which file of it may run, and what its notice says.

use cm_core::release_notes::first_line;
use cm_core::update::{Package, REPOSITORY, Update, asset_name, digest, is_download, pick, sha256_file};
use serde_json::{Value, json};

fn release(tag: &str, preview: bool) -> Value {
    json!({ "tag_name": tag, "prerelease": preview, "draft": false })
}

fn titled(tag: &str, title: &str) -> Value {
    json!({ "tag_name": tag, "prerelease": false, "draft": false, "name": title })
}

fn offered(current: &str, wants_tests: bool, feed: &[Value]) -> Option<Update> {
    pick(&json!(feed).to_string(), current, wants_tests, Package::Installed).unwrap()
}

fn version(current: &str, wants_tests: bool, feed: &[Value]) -> Option<String> {
    offered(current, wants_tests, feed).map(|update| update.version)
}

/// A release with these files, as GitHub describes it.
fn with_files(tag: &str, files: &[(&str, &str, &str)]) -> Value {
    let assets: Vec<Value> = files
        .iter()
        .map(|(name, url, digest)| json!({ "name": name, "browser_download_url": url, "digest": digest, "size": 12345 }))
        .collect();
    json!({ "tag_name": tag, "prerelease": false, "draft": false, "assets": assets })
}

fn good_digest() -> String {
    format!("sha256:{}", "B".repeat(64))
}

fn address(tag: &str, file: &str) -> String {
    format!("https://github.com/{REPOSITORY}/releases/download/{tag}/{file}")
}

// ── which release ──────────────────────────────────────────────────────────────────────────────

#[test]
fn test_builds_are_for_those_who_asked() {
    for (tag, marked) in [("v1.7.4-beta.2", false), ("v1.7.4-rc.1", false), ("v1.7.4", true)] {
        let test = release(tag, marked);
        assert_eq!(version("1.7.3", false, std::slice::from_ref(&test)), None, "{tag}");
        assert!(offered("1.7.3", true, std::slice::from_ref(&test)).unwrap().prerelease, "{tag}");
        assert_eq!(version("1.7.2", false, &[test, release("v1.7.3", false)]).as_deref(), Some("1.7.3"));
    }
}

#[test]
fn a_finished_release_follows_its_test_builds() {
    let (stable, beta) = (release("v1.7.5", false), release("v1.7.5-beta.1", true));
    for feed in [[beta.clone(), stable.clone()], [stable, beta]] {
        for (current, wants_tests) in [("1.7.4", false), ("1.7.4", true), ("1.7.5-beta.1", false), ("1.7.5-beta.1", true)] {
            let update = offered(current, wants_tests, &feed).unwrap();
            assert_eq!((update.version.as_str(), update.prerelease), ("1.7.5", false), "{current}");
        }
        assert_eq!(version("1.7.5", true, &feed), None);
    }
}

#[test]
fn an_unfinished_kind_only_reaches_who_runs_it() {
    let feed =
        [release("v2.0.0-alpha.2", true), release("v1.8.0-beta.3", true), release("v1.7.2-samsung.12", true), release("v1.7.2", false)];
    assert_eq!(version("1.7.1", true, &feed).as_deref(), Some("1.8.0-beta.3"));
    assert_eq!(version("2.0.0-alpha.1", false, &feed).as_deref(), Some("2.0.0-alpha.2"));
    assert_eq!(version("1.7.3", true, &[release("v1.8.0-samsung.1", true)]), None);
    assert_eq!(version("1.7.3", false, &[release("v1.7.3", false), release("v1.7.2", false)]), None);
}

#[test]
fn nonsense_in_the_list_hides_nothing() {
    let feed = [
        Value::Null,
        json!(3),
        json!({}),
        json!({ "draft": false, "tag_name": "v8.0.0" }),
        json!({ "draft": false, "prerelease": "false", "tag_name": "v7.0.0" }),
        json!({ "draft": false, "prerelease": false, "tag_name": 6 }),
        json!({ "draft": true, "prerelease": false, "tag_name": "v5.0.0" }),
        json!({ "draft": false, "prerelease": false, "tag_name": "v1.7.3", "name": {}, "body": 3 }),
    ];
    let update = offered("1.7.2", false, &feed).unwrap();
    assert_eq!((update.version.as_str(), update.notes.as_str(), update.asset), ("1.7.3", "", None));
    for broken in ["{}", "null", "not json", ""] {
        assert!(pick(broken, "1.7.2", false, Package::Portable).is_err(), "{broken:?} doesn't mean up to date");
    }
}

#[test]
fn numbers_no_version_can_have_are_skipped() {
    for tag in ["v999999999999999999999.0.0", "v1.999999999999999999999.0", "v1.7.999999999999999999999"] {
        assert_eq!(version("1.7.2", false, &[titled(tag, "Console Mode 2.0.0")]), None);
        assert_eq!(version("1.7.2", false, &[release(tag, false), release("v1.7.3", false)]).as_deref(), Some("1.7.3"));
    }
}

#[test]
fn an_old_release_is_known_by_its_title() {
    let legacy = titled("release", "Console Mode 1.8.1-beta.10");
    assert_eq!(version("1.7.3", false, std::slice::from_ref(&legacy)), None);
    assert_eq!(version("1.8.1-beta.9", false, &[legacy]).as_deref(), Some("1.8.1-beta.10"));
    assert_eq!(version("1.7.3", false, &[titled("app", "Console Mode 1.8")]).as_deref(), Some("1.8.0"));
}

// ── which file ─────────────────────────────────────────────────────────────────────────────────

#[test]
fn each_package_gets_its_own_file() {
    let files: Vec<String> = [Package::Portable, Package::Installed].into_iter().map(asset_name).chain(["SHA256SUMS.txt".into()]).collect();
    let (urls, digest) = (files.iter().map(|f| address("v1.7.4", f)).collect::<Vec<_>>(), good_digest());
    let listed: Vec<(&str, &str, &str)> = files.iter().zip(&urls).map(|(f, u)| (f.as_str(), u.as_str(), digest.as_str())).collect();
    let feed = json!([with_files("v1.7.4", &listed)]).to_string();
    for package in [Package::Installed, Package::Portable] {
        let update = pick(&feed, "1.7.3", false, package).unwrap().unwrap();
        assert_eq!(update.page, format!("https://github.com/{REPOSITORY}/releases/tag/v1.7.4"));
        let asset = update.asset.unwrap();
        assert_eq!((asset.name, asset.size, asset.sha256), (asset_name(package), 12345, "b".repeat(64)));
    }
}

#[test]
fn without_a_hash_or_from_elsewhere_only_the_page_is_offered() {
    let (name, digest) = (asset_name(Package::Installed), good_digest());
    let own = address("v1.7.4", &name);
    for (url, digest) in [
        (own.as_str(), ""),
        (own.as_str(), "sha1:2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824"),
        (own.as_str(), "sha256:bad"),
        (address("v1.7.3", &name).as_str(), digest.as_str()),
        ("https://example.com/setup.exe", digest.as_str()),
        (own.replace(REPOSITORY, "someone/consolemode").as_str(), digest.as_str()),
        (own.replace("https", "http").as_str(), digest.as_str()),
    ] {
        let update = offered("1.7.3", false, &[with_files("v1.7.4", &[(&name, url, digest)])]).unwrap();
        assert_eq!(update.asset, None, "{url} {digest}");
    }
}

#[test]
fn an_address_is_taken_literally() {
    let is = |url: &str| is_download(url, REPOSITORY, None, "Setup.exe");
    assert!(is(&address("v1", "Setup.exe")));
    assert!(is(&address("v1", "Setup.exe").replace("SENTII1337", "sentii1337")));
    for tag in ["..", ".", "v1/..", "v1%2f..", "v1?x=", "v1#", "v1 ", ""] {
        assert!(!is(&address(tag, "Setup.exe")), "{tag:?}");
    }
    for url in [
        format!("https://github.com/{REPOSITORY}x/releases/download/v1/Setup.exe"),
        format!("https://github.com@example.com/{REPOSITORY}/releases/download/v1/Setup.exe"),
        address("v1", "Other.exe"),
        address("v1", "Setup.exe?x=Setup.exe"),
    ] {
        assert!(!is(&url), "{url}");
    }
    assert!(!is_download(&address("v1", "Setup.cmd"), REPOSITORY, None, "Setup.cmd"));
}

#[test]
fn a_file_is_checked_by_its_content() {
    let path = std::env::temp_dir().join(format!("cm-core-update-{}", std::process::id()));
    std::fs::write(&path, "hello").unwrap();
    let hash = sha256_file(&path);
    std::fs::remove_file(&path).unwrap();
    let hello = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
    assert_eq!(hash.unwrap(), hello);
    assert_eq!(digest(&format!("SHA256:{}", hello.to_uppercase())).as_deref(), Some(hello));
}

// ── its notice ─────────────────────────────────────────────────────────────────────────────────

#[test]
fn the_notice_is_the_first_line_in_the_right_language() {
    let both =
        "## Português (Brasil)\r\n### Novo\r\n- **Primeiro** item\r\n---\r\n## English (US)\r\n- First [item](https://example.com)\r\n";
    assert_eq!(first_line(Some(both), "pt-BR").as_deref(), Some("Primeiro item"));
    assert_eq!(first_line(Some(both), "en-US").as_deref(), Some("First item"));
    assert_eq!(first_line(Some(both), "pl-PL").as_deref(), Some("First item"), "the other languages read English");

    let summed = "- English notes\n<!-- summary pl-PL: Po polsku -->\n<!-- summary de-DE: -->";
    assert_eq!(first_line(Some(summed), "pl-PL").as_deref(), Some("Po polsku"));
    assert_eq!(first_line(Some(summed), "de-DE").as_deref(), Some("English notes"));
    assert_eq!(first_line(Some(summed), "pt-BR").as_deref(), Some("English notes"));
    for empty in [None, Some(""), Some("  \n"), Some("## English (US)\n### Fixed\n")] {
        assert_eq!(first_line(empty, "en-US"), None);
    }
}

#[test]
fn a_long_notice_is_cut_between_characters() {
    let line = first_line(Some(&"ż".repeat(500)), "pl-PL").unwrap();
    assert_eq!(line.chars().count(), 141);
    assert!(line.ends_with('…'));
}
