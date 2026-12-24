//! The settings file: what is read back, and what happens to one that is damaged, foreign or too large.

#[path = "session/folder.rs"]
mod folder;

use std::fs;

use cm_core::config::{Config, ConfigStore, ConfigWarning, SaveError};
use cm_core::display::Mode;
use cm_core::launcher::LauncherId;
use folder::Folder;

fn chosen() -> Config {
    let mut config = Config {
        focus_monitor: "MONITOR\\SAM0003\\0003".into(),
        hide_monitors: vec!["MONITOR\\DEL0001\\0001".into()],
        hdr_enable: true,
        fps_limit: 60,
        session_power_plan: Some("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c".into()),
        custom_app_path: r"C:\Games\Żółć — “Übel”.exe".into(),
        ..Config::default()
    };
    config.set_mode("MONITOR\\SAM0003\\0003", Some(Mode { width: 3840, height: 2160, frequency: 120, exact_rate: None }));
    config.set_launcher(&LauncherId::Playnite);
    Config::parse(&config.to_json().unwrap()).unwrap()
}

fn in_folder(folder: &Folder) -> ConfigStore {
    let mut store = ConfigStore::new(folder.path().join("config.json"));
    store.load();
    store
}

#[test]
fn settings_are_read_back_as_they_were_written() {
    let folder = Folder::new();
    let config = chosen();
    in_folder(&folder).save(&config).unwrap();
    let loaded = in_folder(&folder).load();
    assert_eq!((loaded.config, loaded.warning, loaded.first_run), (config, None, false));
}

#[test]
fn what_another_version_added_is_kept() {
    let config =
        Config::parse(r#"{"version":3,"focusMonitor":"A","fromTheFuture":{"a":[1,2]},"appearance":{"theme":"x","glow":7}}"#).unwrap();
    let again: serde_json::Value = serde_json::from_str(&config.to_json().unwrap()).unwrap();
    assert_eq!(again["fromTheFuture"]["a"][1], 2);
    assert_eq!(again["appearance"]["glow"], 7);
    assert_eq!(again["focusMonitor"], "A");
}

#[test]
fn values_out_of_range_are_put_right() {
    let json = r#"{"version":3,"appearance":{"textScale":77},"controls":{"pointerSpeed":0},"sessionPowerPlan":"rm -rf","hideMonitors":[""," ","B"]}"#;
    let config = Config::parse(json).unwrap();
    assert_eq!((config.appearance.text_scale, config.controls.pointer_speed), (100, 25));
    assert_eq!((config.session_power_plan, config.hide_monitors), (None, vec!["B".to_string()]));
}

#[test]
fn a_damaged_file_gives_the_last_good_settings_and_is_kept() {
    let folder = Folder::new();
    let file = folder.path().join("config.json");
    let mut store = in_folder(&folder);
    let good = chosen();
    store.save(&good).unwrap();
    store.save(&Config { fps_limit: 40, ..good.clone() }).unwrap();
    // what a power cut can leave behind
    fs::write(&file, vec![0; 900]).unwrap();

    let loaded = store.load();
    assert_eq!(loaded.warning, Some(ConfigWarning::BackupLoaded));
    assert_eq!(loaded.config.fps_limit, good.fps_limit);
    store.save(&loaded.config).unwrap();
    assert_eq!(in_folder(&folder).load().warning, None);
    let damaged = folder.leftovers().into_iter().filter(|name| name.contains(".invalid-")).count();
    assert_eq!(damaged, 1, "the damaged file is still there to look at");
}

#[test]
fn without_a_copy_the_defaults_come_with_a_warning() {
    let folder = Folder::new();
    fs::write(folder.path().join("config.json"), "{\"version\":").unwrap();
    let loaded = in_folder(&folder).load();
    assert_eq!((loaded.warning, loaded.first_run), (Some(ConfigWarning::DefaultsLoaded), false));
}

#[test]
fn a_file_someone_else_changed_is_not_overwritten() {
    let folder = Folder::new();
    let file = folder.path().join("config.json");
    let mut store = in_folder(&folder);
    store.save(&chosen()).unwrap();
    let theirs = Config { fps_limit: 30, ..chosen() }.to_json().unwrap();
    fs::write(&file, &theirs).unwrap();
    assert_eq!(store.save(&Config { fps_limit: 90, ..chosen() }), Err(SaveError::Changed));
    assert_eq!(fs::read_to_string(&file).unwrap(), theirs);
}

#[test]
fn a_file_that_is_too_large_is_neither_read_nor_replaced() {
    let folder = Folder::new();
    let file = folder.path().join("config.json");
    fs::write(&file, vec![b' '; 40 << 20]).unwrap();
    let mut store = in_folder(&folder);
    assert_eq!(store.load().warning, Some(ConfigWarning::TooLarge));
    assert_eq!(store.save(&chosen()), Err(SaveError::TooLarge));
    assert_eq!(fs::metadata(&file).unwrap().len(), 40 << 20);
}

/// Whatever is in the file, reading it ends with settings or with an error, never with a crash.
#[test]
fn damage_of_any_kind_is_survived() {
    let json = chosen().to_json().unwrap().into_bytes();
    let mut dice = 0x2545_F491_4F6C_DD1D_u64;
    let mut roll = |sides: usize| {
        dice ^= dice << 13;
        dice ^= dice >> 7;
        dice ^= dice << 17;
        dice as usize % sides
    };
    let (mut read, mut refused) = (0, 0);
    for _ in 0..3000 {
        let mut text = json.clone();
        for _ in 0..=roll(4) {
            let at = roll(text.len());
            match roll(4) {
                0 => text.truncate(at.max(1)),
                1 => text[at] = b"{}[]\",:0-e.\\nt "[roll(15)],
                2 => drop(text.remove(at)),
                _ => text.insert(at, text[roll(text.len())]),
            }
        }
        match Config::parse(&String::from_utf8_lossy(&text)) {
            Ok(config) => {
                // and what was read can be written and read again
                assert_eq!(Config::parse(&config.to_json().unwrap()).as_ref(), Ok(&config));
                read += 1;
            }
            Err(_) => refused += 1,
        }
    }
    assert!(read > 100 && refused > 100, "{read} read, {refused} refused");
}
