//! Which release of this fork to offer, and which file of it. Nothing is offered as an update without the
//! exact file name, an address in this repository and the SHA-256 GitHub publishes for it.

use std::fs::File;
use std::io::Read;
use std::path::Path;

use semver::Version;
use serde_json::Value;
use sha2::{Digest, Sha256};

pub const REPOSITORY: &str = "SENTII1337/consolemode";
pub const MAX_DOWNLOAD: u64 = 1024 * 1024 * 1024;
/// Inno Setup: updates in place, closes this app through Restart Manager and opens it again.
pub const INSTALLER_ARGUMENTS: &str = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS";

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Package {
    Installed,
    Portable,
}

/// A file to download, already checked to be one we would run.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Asset {
    pub name: String,
    pub url: String,
    /// Lower-case hex.
    pub sha256: String,
    /// 0 when GitHub doesn't say.
    pub size: u64,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Update {
    pub version: String,
    pub notes: String,
    pub page: String,
    pub prerelease: bool,
    /// None: only the release page can be opened.
    pub asset: Option<Asset>,
}

pub fn feed() -> String {
    format!("https://api.github.com/repos/{REPOSITORY}/releases?per_page=15")
}

pub fn asset_name(package: Package) -> String {
    let platform = match std::env::consts::ARCH {
        "x86_64" => "x64",
        "aarch64" => "arm64",
        other => other,
    };
    match package {
        Package::Installed => format!("ConsoleMode-Setup-{platform}.exe"),
        Package::Portable => format!("ConsoleMode-Portable-{platform}.exe"),
    }
}

fn is_segment(text: &str) -> bool {
    (1..=180).contains(&text.len())
        && text.starts_with(|c: char| c.is_ascii_alphanumeric())
        && !text.ends_with('.')
        && text.chars().all(|c| c.is_ascii_alphanumeric() || matches!(c, '.' | '-' | '_' | '+'))
}

/// Whether an address is a program from this repository's own releases.
pub fn is_download(url: &str, repository: &str, tag: Option<&str>, name: &str) -> bool {
    let Some(rest) = url
        .strip_prefix("https://github.com/")
        .and_then(|r| r.get(..repository.len()).filter(|p| p.eq_ignore_ascii_case(repository)).map(|_| &r[repository.len()..]))
    else {
        return false;
    };
    let Some((release, file)) = rest.strip_prefix("/releases/download/").and_then(|r| r.split_once('/')) else { return false };
    is_segment(release)
        && is_segment(file)
        && file.to_ascii_lowercase().ends_with(".exe")
        && file == name
        && tag.is_none_or(|t| t == release)
}

/// The hash in GitHub's `sha256:<hex>`.
pub fn digest(text: &str) -> Option<String> {
    let (kind, hex) = text.split_once(':')?;
    (kind.eq_ignore_ascii_case("sha256") && hex.len() == 64 && hex.bytes().all(|b| b.is_ascii_hexdigit())).then(|| hex.to_ascii_lowercase())
}

fn text<'a>(value: &'a Value, name: &str) -> &'a str {
    value.get(name).and_then(Value::as_str).unwrap_or("")
}

/// A release asset, if everything needed to trust it is there.
pub fn check_asset(asset: &Value, repository: &str, tag: &str) -> Option<Asset> {
    let (name, url) = (text(asset, "name"), text(asset, "browser_download_url"));
    let sha256 = digest(text(asset, "digest"))?;
    if !is_download(url, repository, Some(tag), name) {
        return None;
    }
    let size = match asset.get("size") {
        None => 0,
        Some(size) => size.as_u64().filter(|s| (1..=MAX_DOWNLOAD).contains(s))?,
    };
    Some(Asset { name: name.into(), url: url.into(), sha256, size })
}

/// The version inside a tag, or in the title when an old tag names none at all.
fn release_version(tag: &str, title: &str) -> Option<Version> {
    fn find(text: &str) -> Option<Option<Version>> {
        static PATTERN: std::sync::LazyLock<regex::Regex> =
            std::sync::LazyLock::new(|| regex::Regex::new(r"(\d+)\.(\d+)(?:\.(\d+))?(?:-([0-9A-Za-z.\-]+))?").expect("valid pattern"));
        let found = PATTERN.captures(text)?;
        let part = |i| found.get(i).map_or("0", |m| m.as_str());
        let pre = found.get(4).map(|m| format!("-{}", m.as_str())).unwrap_or_default();
        Some(Version::parse(&format!("{}.{}.{}{pre}", part(1), part(2), part(3))).ok())
    }
    find(tag).or_else(|| find(title)).flatten()
}

fn label(version: &Version) -> &str {
    version.pre.split('.').next().unwrap_or("")
}

/// Stable builds are for everyone. Test builds go to who asked for them and to who already runs one;
/// an unfinished kind (alpha) only to who runs that same kind.
fn is_offered(version: &Version, current: &Version, wants_tests: bool) -> bool {
    if version.pre.is_empty() {
        return true;
    }
    let kind = label(version).to_ascii_lowercase();
    (wants_tests || !current.pre.is_empty())
        && (kind.starts_with("beta") || kind.starts_with("rc") || kind.eq_ignore_ascii_case(label(current)))
}

/// The newest release above `current` in GitHub's list, or None when this one is the latest.
pub fn pick(releases: &str, current: &str, wants_tests: bool, package: Package) -> Result<Option<Update>, String> {
    let current = Version::parse(current).map_err(|e| e.to_string())?;
    let list: Value = serde_json::from_str(releases).map_err(|e| format!("resposta do GitHub ilegível: {e}"))?;
    let wanted = asset_name(package);
    let mut best: Option<(Version, Update)> = None;
    for release in list.as_array().ok_or("resposta do GitHub inesperada")? {
        let flag = |name: &str| release.get(name).and_then(Value::as_bool);
        let (Some(false), Some(marked)) = (flag("draft"), flag("prerelease")) else { continue };
        let tag = text(release, "tag_name");
        let Some(version) = release_version(tag, text(release, "name")) else { continue };
        if version <= current || best.as_ref().is_some_and(|(b, _)| version <= *b) || !is_offered(&version, &current, wants_tests) {
            continue;
        }
        // a stable-looking tag GitHub marks as a test build is still a test build
        let prerelease = marked || !version.pre.is_empty();
        if prerelease && !wants_tests && current.pre.is_empty() {
            continue;
        }
        let asset = release
            .get("assets")
            .and_then(Value::as_array)
            .and_then(|a| a.iter().find(|a| text(a, "name").eq_ignore_ascii_case(&wanted)))
            .and_then(|a| check_asset(a, REPOSITORY, tag));
        best = Some((
            version.clone(),
            Update { version: version.to_string(), notes: text(release, "body").into(), page: page(tag), prerelease, asset },
        ));
    }
    Ok(best.map(|(_, update)| update))
}

fn page(tag: &str) -> String {
    if is_segment(tag) {
        format!("https://github.com/{REPOSITORY}/releases/tag/{tag}")
    } else {
        format!("https://github.com/{REPOSITORY}/releases")
    }
}

/// SHA-256 of a file in lower-case hex.
pub fn sha256_file(path: &Path) -> std::io::Result<String> {
    let (mut file, mut hash, mut buffer) = (File::open(path)?, Sha256::new(), vec![0u8; 1 << 16]);
    loop {
        let n = file.read(&mut buffer)?;
        if n == 0 {
            break;
        }
        hash.update(&buffer[..n]);
    }
    Ok(hash.finalize().iter().map(|b| format!("{b:02x}")).collect())
}
