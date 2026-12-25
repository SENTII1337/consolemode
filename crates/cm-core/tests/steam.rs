//! Steam's files, whole and damaged, and the launchers in which the pad is a mouse.

use std::path::{Path, PathBuf};
use std::time::Duration;

use cm_core::launcher_pointer::{PointerProfile, SteamLease, owns_image, shortcut_allowed, steam_programs};
use cm_core::steam::{
    MAX_INDEX_BYTES, PutAway, display_name, find_shortcut, installed_app_ids, is_big_picture, is_client_window, library_paths,
    manifest_name, parse_manifest, put_away,
};

// ── manifests ──────────────────────────────────────────────────────────────────────────────────

fn manifest(id: u32, name: &str, state: u32) -> String {
    format!(
        r#""AppState"
        {{
            "appid" "{id}"   // a comment
            "name" "{name}"
            "installdir" "game{id}"
            "StateFlags" "{state}"
            "InstalledDepots" {{ "42" {{ "name" "wrong" }} }}
        }}"#
    )
}

#[test]
fn an_installed_game_is_read_with_its_own_name() {
    let game = parse_manifest(&manifest(42, r#"Żółw \"quoted\" 🎮"#, 4), 42).unwrap();
    assert_eq!((game.app_id, game.name.as_str(), game.folder.as_str()), (42, "Żółw \"quoted\" 🎮", "game42"));
    assert_eq!(parse_manifest(&format!("\u{feff}{}", manifest(42, "Game", 4)), 42).unwrap().name, "Game");
}

#[test]
fn a_game_that_is_not_all_there_is_no_game() {
    for (text, why) in [
        (manifest(41, "Mismatch", 4), "another game's file"),
        (manifest(42, "Gone", 1), "not installed"),
        (manifest(42, "Broken", 5), "to be updated"),
        (manifest(42, "Leaving", 2052), "being removed"),
        (manifest(42, "", 4), "no name"),
        (manifest(42, "Two\nlines", 4), "a name over two lines"),
        (manifest(42, &"x".repeat(513), 4), "an endless name"),
        (manifest(42, "Up", 4).replace("game42", ".."), "a folder outside the library"),
        (manifest(42, "Up", 4).replace("game42", "../Other"), "a path"),
        (manifest(42, "Up", 4).replace("game42", r"a\\b"), "a path"),
        (manifest(42, "Up", 4).replace("game42", "C:"), "a drive"),
        (manifest(42, "Up", 4).replace("game42", "game42 "), "a name Windows would change"),
        (manifest(42, "Twice", 4).replace("\"name\"", "\"appid\" \"42\" \"name\""), "a field twice"),
        (format!("{} \"more\"", manifest(42, "More", 4)), "something behind the end"),
    ] {
        assert_eq!(parse_manifest(&text, 42), None, "{why}");
    }
    assert_eq!(parse_manifest(&manifest(0, "Zero", 4), 0), None);
}

#[test]
fn half_a_file_is_no_file() {
    let whole = manifest(42, "Game", 4);
    for length in (0..whole.len()).filter(|n| whole.is_char_boundary(*n)) {
        assert_eq!(parse_manifest(&whole[..length], 42), None, "{length} bytes");
        assert_eq!(manifest_name(&whole[..length]), None, "{length} bytes");
    }
    let deep = format!(r#""AppState" {{ {} "#, r#""x" { "#.repeat(100_000));
    assert_eq!(parse_manifest(&deep, 42), None);
}

#[test]
fn a_game_that_is_updating_still_has_a_name() {
    assert_eq!(manifest_name(&manifest(42, "  Game  ", 1026)).as_deref(), Some("Game"));
    assert_eq!(display_name(" "), None);
}

#[test]
fn libraries_are_listed_once_each() {
    let index = r#""libraryfolders" {
        "0" { "path" "C:\\Program Files (x86)\\Steam" "apps" { "228980" "1" "42" "123456" } }
        "1" { "path" "D:\\gry Łódź" "apps" { "42" "1" "0" "5" "7" "9" } }
        "2" { "path" "c:\\program files (x86)\\steam" }
        "3" { "path" "" }
    }"#;
    assert_eq!(library_paths(index), [r"C:\Program Files (x86)\Steam", r"D:\gry Łódź"]);
    assert_eq!(installed_app_ids(index), [228980, 42, 7]);
    assert!(library_paths("\"path\" \"unfinished").is_empty());
}

// ── the user's own shortcuts ───────────────────────────────────────────────────────────────────

const ID: u32 = 0xABCD_EF12;

/// `shortcuts.vdf` as Steam writes it, with the same shortcut this many times.
fn shortcuts(entries: usize) -> Vec<u8> {
    let name = |out: &mut Vec<u8>, text: &str| {
        out.extend(text.as_bytes());
        out.push(0);
    };
    let mut out = vec![0];
    name(&mut out, "shortcuts");
    for index in 0..entries {
        out.push(0);
        name(&mut out, &index.to_string());
        out.push(2);
        name(&mut out, "appid");
        out.extend(ID.to_le_bytes());
        for (key, value) in [
            ("appname", "Gra żółw"),
            ("exe", "\"C:\\GOG\\GalaxyClient.exe\""),
            ("StartDir", "\"C:\\Games\\Test\""),
            ("LaunchOptions", "/command=runGame /gameId=1"),
        ] {
            out.push(1);
            name(&mut out, key);
            name(&mut out, value);
        }
        out.push(0);
        name(&mut out, "tags");
        out.push(1);
        name(&mut out, "0");
        name(&mut out, "Controller");
        out.extend([8, 8]);
    }
    out.extend([8, 8]);
    out
}

#[test]
fn a_shortcut_keeps_its_exact_command() {
    let found = find_shortcut(&shortcuts(1), ID).unwrap();
    assert_eq!(found.app_id, ID);
    assert_eq!(found.program, "\"C:\\GOG\\GalaxyClient.exe\"");
    assert_eq!(found.arguments, "/command=runGame /gameId=1");
    assert_eq!(found.folder, "\"C:\\Games\\Test\"");
}

#[test]
fn a_shortcut_that_is_unclear_is_none() {
    assert_eq!(find_shortcut(&shortcuts(1), 1), None);
    assert_eq!(find_shortcut(&shortcuts(1), 0), None);
    assert_eq!(find_shortcut(&shortcuts(2), ID), None, "two with one id");
    assert_eq!(find_shortcut(&vec![0; MAX_INDEX_BYTES as usize + 1], ID), None);
    let data = shortcuts(1);
    for length in 0..data.len() {
        assert_eq!(find_shortcut(&data[..length], ID), None, "{length} bytes");
    }
    assert_eq!(find_shortcut(&[&data[..], &[8]].concat(), ID), None);
    for (at, byte) in [(0, 5), (0, 9), (data.len() - 1, 0)] {
        let mut damaged = data.clone();
        damaged[at] = byte;
        assert_eq!(find_shortcut(&damaged, ID), None);
    }
    assert_eq!(find_shortcut(&[0, b'a', 0].repeat(50_000), ID), None, "folders without an end");
}

// ── the launchers a pad may steer ──────────────────────────────────────────────────────────────

fn profile(program: &str) -> PointerProfile {
    PointerProfile { program: PathBuf::from(program), folder: PathBuf::from(r"C:\Games\Example") }
}

#[test]
fn the_pad_is_a_mouse_only_in_the_launcher_that_was_started() {
    let galaxy = profile(r"C:\GOG\GalaxyClient.exe");
    for (image, owned) in [
        (r"C:\Games\Example\REDprelauncher.exe", true),
        (r"c:/games/example/sub/REDlauncher.exe", true),
        (r"C:\Games\Example2\REDprelauncher.exe", false),
        (r"C:\Games\Other\REDprelauncher.exe", false),
        (r"C:\Games\Example\bin\x64\Cyberpunk2077.exe", false),
        (r"C:\GOG\GalaxyClient.exe", true),
        (r"C:\Other\GalaxyClient.exe", false),
        ("", false),
    ] {
        assert_eq!(owns_image(&galaxy, image, None), owned, "{image}");
    }
    let everywhere = PointerProfile { folder: PathBuf::from(r"C:\"), ..galaxy };
    assert!(!owns_image(&everywhere, r"C:\Games\Other\REDprelauncher.exe", None), "a whole drive is no game's folder");
}

#[test]
fn the_shared_redlauncher_belongs_to_the_games_that_use_it() {
    let shared = Path::new(r"C:\Users\Lab\AppData\Local\Programs\CD Projekt Red\REDlauncher\REDlauncher.exe");
    let image = shared.to_str().unwrap();
    for (program, owned) in [
        ("GalaxyClient.exe", true),
        ("Cyberpunk2077.exe", true),
        ("witcher3.exe", true),
        ("REDprelauncher.exe", true),
        ("unrelated.exe", false),
        ("launcher.exe", false),
    ] {
        let profile = profile(&format!(r"C:\Games\Example\{program}"));
        assert_eq!(owns_image(&profile, image, Some(shared)), owned, "{program}");
        assert!(!owns_image(&profile, image, None));
        assert!(!owns_image(&profile, r"C:\Other\REDlauncher.exe", Some(shared)));
        assert!(!owns_image(&profile, &format!("{image}.exe"), Some(shared)));
    }
    assert!(!shortcut_allowed("steam.exe") && !shortcut_allowed(r"D:\x\launcher.exe"));
    assert_eq!(steam_programs(123).len(), 0);
}

#[test]
fn a_launcher_that_restarts_keeps_the_mouse_for_a_while() {
    let s = Duration::from_secs;
    let galaxy = Some(profile("GalaxyClient.exe"));
    let started = || {
        let mut lease = SteamLease::default();
        assert_eq!(lease.select(Some(7), 1, galaxy.clone(), s(0)), galaxy);
        lease
    };
    let mut lease = started();
    assert_eq!(lease.select(Some(0), 1, None, s(2)), galaxy);
    assert_eq!(lease.select(Some(0), 1, None, s(91)), None);
    assert_eq!(started().select(Some(0), 2, None, s(1)), None, "another Steam account");
    assert_eq!(started().select(Some(8), 1, None, s(1)), None, "another game");
    assert_eq!(started().select(None, 1, None, s(1)), None, "Steam doesn't say");
}

// ── Steam's windows ────────────────────────────────────────────────────────────────────────────

#[test]
fn big_picture_is_steams_own_window() {
    assert!(is_big_picture("Steam Big Picture Mode", "SDL_app", false, "steamwebhelper"));
    assert!(is_big_picture("Tryb Big Picture", "Chrome", false, "Steam"));
    assert!(is_big_picture("", "SDL_app", true, "steam"), "a translated title");
    assert!(!is_big_picture("Steam", "SDL_app", false, "steam"));
    assert!(!is_big_picture("Big Picture", "SDL_app", true, "game"));
}

#[test]
fn only_the_clients_own_window_is_asked_to_close() {
    assert!(is_client_window("steamwebhelper", " Steam ", "SDL_app", true, false));
    for (process, title, class, visible, owned) in [
        ("game", "Steam", "SDL_app", true, false),
        ("steam", "Friends", "SDL_app", true, false),
        ("steam", "Steam", "Dialog", true, false),
        ("steam", "Steam", "SDL_app", false, false),
        ("steam", "Steam", "SDL_app", true, true),
    ] {
        assert!(!is_client_window(process, title, class, visible, owned));
    }
}

#[test]
fn steam_is_only_put_away_when_nothing_speaks_against_it() {
    assert_eq!(put_away(true, true, true, Some(0)), PutAway::CloseToTray);
    assert_eq!(put_away(false, true, true, Some(0)), PutAway::NotOurs);
    assert_eq!(put_away(true, false, true, Some(0)), PutAway::SettingOff);
    assert_eq!(put_away(true, true, false, Some(0)), PutAway::NotRunning);
    assert_eq!(put_away(true, true, true, Some(42)), PutAway::GameRunning(42));
    assert_eq!(put_away(true, true, true, None), PutAway::Unknown);
}
