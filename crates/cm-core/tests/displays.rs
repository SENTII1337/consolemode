//! What a screen says about itself, the modes it has, and which one is suggested to play on.

use cm_core::display::{
    Connection, Mode, ModeSource, Rate, Screen, SuggestionReason, Wiring, assign_sources, hdmi_input, is_temporary_name, merge_timings,
    mode_for_size, mode_options, monitor_id, offered, parse_device_path, parse_edid, suggest_destination,
};
use cm_core::mode_cache;

const FILM: Rate = Rate { numerator: 60000, denominator: 1001 };
const SIXTY: Rate = Rate { numerator: 60, denominator: 1 };

fn mode(width: u32, height: u32, frequency: u32) -> Mode {
    Mode { width, height, frequency, exact_rate: None }
}

fn exact(frequency: u32, rate: Rate) -> Mode {
    Mode { exact_rate: Some(rate), ..mode(1920, 1080, frequency) }
}

// ── who a screen is ────────────────────────────────────────────────────────────────────────────

#[test]
fn ids_have_the_form_every_version_saved() {
    let path = r"\\?\DISPLAY#GSM5B7F#5&2d8e1c7&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
    assert_eq!(parse_device_path(path), Some(("GSM5B7F".into(), r"DISPLAY\GSM5B7F\5&2d8e1c7&0&UID4352".into())));
    assert_eq!(parse_device_path(""), None);
    assert_eq!(parse_device_path(r"\\?\DISPLAY#GSM5B7F"), None);
    let key = r"{4d36e96e-e325-11ce-bfc1-08002be10318}\0004";
    assert_eq!(monitor_id("GSM5B7F", Some(key)), format!(r"MONITOR\GSM5B7F\{key}"));
    assert_eq!(monitor_id("GSM5B7F", None), "");
    assert!(is_temporary_name(r"\\.\display12") && !is_temporary_name(r"MONITOR\GSM5B7F") && !is_temporary_name(""));
}

/// A 128-byte block whose checksum fits.
fn block(change: impl FnOnce(&mut [u8])) -> Vec<u8> {
    let mut b = vec![0u8; 128];
    change(&mut b);
    b[127] = 0u8.wrapping_sub(b[..127].iter().fold(0, |s: u8, x| s.wrapping_add(*x)));
    b
}

fn base(extensions: u8) -> Vec<u8> {
    block(|b| {
        b[..8].copy_from_slice(&[0, 255, 255, 255, 255, 255, 255, 0]);
        b[126] = extensions;
    })
}

/// The extension with the HDMI address `a.b.c.d` in its vendor block.
fn hdmi(address: [u8; 2]) -> Vec<u8> {
    block(|b| {
        b[..4].copy_from_slice(&[2, 3, 10, 0]);
        b[4..10].copy_from_slice(&[3 << 5 | 5, 3, 12, 0, address[0], address[1]]);
    })
}

#[test]
fn a_screen_says_its_name_serial_and_best_mode() {
    let mut edid = vec![0u8; 128];
    edid[54..62].copy_from_slice(&[0x08, 0xE8, 0x00, 0, 0xF0, 0x70, 0, 0x80]);
    for (at, tag, text) in [(72, 0xFC, &b"LG TV SSCR2\n "[..]), (90, 0xFF, &b"0x01010101\n  "[..])] {
        edid[at + 3] = tag;
        edid[at + 5..at + 18].copy_from_slice(text);
    }
    (edid[21], edid[22]) = (121, 68);
    let read = parse_edid(&edid);
    assert_eq!((read.name.as_str(), read.serial.as_str()), ("LG TV SSCR2", "0x01010101"));
    assert_eq!((read.preferred, read.size_cm), ((3840, 2160), Some((121, 68))));
    assert_eq!(parse_edid(&[]), Default::default());
    assert_eq!(parse_edid(&[0; 127]), Default::default());
}

#[test]
fn the_tv_input_is_known_only_when_the_screen_proves_it() {
    let read = |blocks: &[Vec<u8>]| hdmi_input(&blocks.concat());
    assert_eq!(read(&[base(1), hdmi([0x30, 0])]), Some(3));
    assert_eq!(read(&[base(2), hdmi([0x20, 0]), hdmi([0x20, 0])]), Some(2));
    assert_eq!(read(&[base(0)]), None);
    assert_eq!(read(&[base(1), hdmi([0x31, 0])]), None, "behind a receiver");
    assert_eq!(read(&[base(1), hdmi([0x50, 0])]), None, "no such input");
    assert_eq!(read(&[base(2), hdmi([0x20, 0]), hdmi([0x30, 0])]), None, "two answers");
    assert_eq!(read(&[base(2), hdmi([0x20, 0])]), None, "a part is missing");
    let mut broken = hdmi([0x30, 0]);
    broken[127] ^= 1;
    assert_eq!(read(&[base(1), broken]), None);
    // a length that points outside its block
    let long = block(|b| b[..5].copy_from_slice(&[2, 3, 6, 0, 3 << 5 | 31]));
    assert_eq!(read(&[base(1), long]), None);
}

#[test]
fn a_screen_that_is_off_keeps_the_output_it_had() {
    let wired = |target, active, preferred| Wiring { target, active, preferred, candidates: vec![0, 1, 2] };
    let screens = [
        wired("desk", Some(0), None),
        wired("tv", None, Some(0)), // the desk has its last one
        wired("side", None, Some(2)),
        wired("projector", None, None),
    ];
    let mut given = assign_sources(&screens.iter().collect::<Vec<_>>());
    given.sort_unstable();
    assert_eq!(given.iter().find(|(t, _)| *t == "desk"), Some(&("desk", 0)));
    let mut used: Vec<i32> = given.iter().map(|(_, s)| *s).collect();
    used.sort_unstable();
    assert_eq!(used, [0, 1, 2], "every output once, and nobody gets one twice: {given:?}");
    assert!(!given.iter().any(|(t, _)| *t == "projector"));
}

// ── rates ──────────────────────────────────────────────────────────────────────────────────────

#[test]
fn a_screen_is_in_the_mode_that_was_asked_for() {
    for (asked, now, same) in [
        // a TV asked for 60 runs at 59.94, which Windows calls 59
        (mode(2560, 1440, 60), mode(2560, 1440, 59), true),
        (mode(2560, 1440, 60), mode(2560, 1440, 60), true),
        (mode(3840, 2160, 24), mode(3840, 2160, 23), true),
        (mode(1920, 1080, 144), mode(1920, 1080, 143), true),
        (mode(2560, 1440, 60), mode(2560, 1440, 50), false),
        (mode(1920, 1080, 120), mode(1920, 1080, 60), false),
        // 59 is a mode of its own in the list
        (mode(2560, 1440, 59), mode(2560, 1440, 60), false),
        (mode(2560, 1440, 60), mode(3840, 2160, 60), false),
        (mode(2560, 1440, 60), mode(2560, 1600, 60), false),
        (mode(2560, 1440, 0), mode(2560, 1440, 59), true),
        (mode(0, 0, 60), mode(3840, 2160, 59), true),
    ] {
        assert_eq!(asked.fits(&now, true), same, "{asked:?} {now:?}");
    }
    assert!(!mode(2560, 1440, 60).fits(&mode(2560, 1440, 59), false), "nothing was asked of the driver yet");
}

#[test]
fn one_whole_number_can_cover_two_real_rates() {
    let gdi = [mode(1920, 1080, 60); 2];
    let modes = merge_timings(&gdi, &[(1920, 1080, FILM), (1920, 1080, SIXTY), (1920, 1080, Rate { numerator: 60000, denominator: 1000 })]);
    assert_eq!(modes, [exact(60, SIXTY), exact(60, FILM)]);
    assert_ne!(modes[0].key(), modes[1].key());
    assert!(!modes[0].rate_matches(60, Some(FILM), true));
    assert!(!modes[1].rate_matches(60, None, true));
    assert!(modes[1].rate_matches(59, Some(Rate { numerator: 5994, denominator: 100 }), false));
}

#[test]
fn a_rate_the_driver_does_not_list_is_never_offered() {
    let doubled = Rate { numerator: 120000, denominator: 1001 };
    let modes = merge_timings(
        &[mode(1920, 1080, 59), mode(1920, 1080, 60)],
        &[(3840, 2160, FILM), (1920, 1080, Rate { numerator: 60, denominator: 0 }), (1920, 1080, doubled)],
    );
    assert_eq!(modes, [mode(1920, 1080, 60), mode(1920, 1080, 59)]);
    assert_eq!(offered(&modes, &exact(60, FILM), (1920, 1080)), None);
    assert!(offered(&modes, &mode(1920, 1080, 60), (1920, 1080)).is_some());
    for bad in
        [exact(60, Rate { numerator: 60, denominator: 0 }), exact(120, FILM), exact(60, Rate { numerator: u32::MAX, denominator: 1 })]
    {
        assert!(!bad.is_valid(), "{bad:?}");
    }
}

#[test]
fn a_wish_for_a_rate_alone_keeps_the_size_there_is() {
    let only = Mode { width: 0, height: 0, ..exact(59, FILM) };
    assert_eq!(offered(&[exact(60, FILM)], &only, (3840, 2160)), None);
    assert_eq!(offered(&[exact(60, SIXTY)], &only, (1920, 1080)), None);
    assert_eq!(offered(&[exact(60, FILM)], &only, (1920, 1080)), Some(exact(60, FILM)));
}

#[test]
fn a_saved_mode_reads_the_same_in_every_language() {
    let film = exact(59, FILM);
    assert_eq!((film.rate_text(','), film.rate_text('.')), ("59,94".to_string(), "59.94".to_string()));
    assert_eq!(serde_json::from_str::<Mode>(&serde_json::to_string(&film).unwrap()).unwrap(), film);
    assert_eq!(mode(1920, 1080, 60).key(), "1920x1080@60");
    assert_eq!(mode(1920, 1080, 60).label('.'), "1920 × 1080 @ 60 Hz");
    assert!(!serde_json::to_string(&mode(1920, 1080, 60)).unwrap().contains("exactRate"));
    // a negative number in a settings file is "not set"
    assert_eq!(serde_json::from_str::<Mode>(r#"{"width":-1,"height":0,"frequency":60}"#).unwrap(), mode(0, 0, 60));
}

// ── the list to pick from ──────────────────────────────────────────────────────────────────────

fn tv(active: bool) -> Screen {
    Screen { monitor_id: "TV".into(), name: "D1".into(), max_size: (3840, 2160), active, ..Screen::default() }
}

#[test]
fn the_list_of_a_screen_that_is_on_is_what_the_driver_offers_and_the_saved_choice() {
    let live = [mode(1920, 1080, 240)];
    let options = mode_options(&tv(true), &live, &[mode(3840, 2160, 119)], None);
    assert_eq!(options.iter().map(|o| (o.mode, o.source)).collect::<Vec<_>>(), [(live[0], ModeSource::Offered)]);
    let saved = mode(1920, 1080, 60);
    let options = mode_options(&tv(true), &live, &[], Some(&saved));
    assert_eq!(options.last().map(|o| (o.mode, o.source)), Some((saved, ModeSource::Saved)));
    assert_eq!(mode_options(&tv(true), &live, &[], Some(&live[0])).len(), 1);
}

#[test]
fn a_screen_that_is_off_shows_what_it_had_and_what_is_likely() {
    let known = [mode(3840, 2160, 120), mode(3840, 2160, 119)];
    let options = mode_options(&tv(false), &[], &known, None);
    let mut keys: Vec<String> = options.iter().map(|o| o.mode.key()).collect();
    keys.sort_unstable();
    keys.dedup();
    assert_eq!(keys.len(), options.len(), "nothing twice");
    for m in known {
        assert_eq!(options.iter().filter(|o| o.mode == m).map(|o| o.source).collect::<Vec<_>>(), [ModeSource::Remembered]);
    }
    assert!(options.iter().any(|o| o.source == ModeSource::Estimated));
    assert!(!options.iter().any(|o| o.mode.width >= 3840 && o.mode.frequency > 120), "nobody promises 4K at 144");
    // a guessed size starts at a rate nearly every screen has, a known one at its best
    let pick = |size| mode_for_size(&options, size, None).map(|o| (o.mode.frequency, o.source));
    assert_eq!(pick((1920, 1080)), Some((60, ModeSource::Estimated)));
    assert_eq!(pick((3840, 2160)), Some((120, ModeSource::Remembered)));
    assert_eq!(pick((800, 600)), None);
    assert_eq!(mode_for_size(&options, (3840, 2160), Some(&mode(1920, 1080, 119))).map(|o| o.mode.frequency), Some(119));
}

#[test]
fn modes_are_remembered_for_a_screen_and_never_for_a_number() {
    let key = |s: Screen| s.mode_cache_key();
    assert_eq!(key(tv(true)).as_deref(), Some("TV"));
    assert_eq!(key(Screen { device_path: "device-path".into(), ..Screen::default() }).as_deref(), Some("device-path"));
    let by_serial = Screen { hardware_id: "SAM123".into(), serial: "1234".into(), ..Screen::default() };
    assert_eq!(key(by_serial.clone()).as_deref(), Some("SAM123#1234"));
    assert_eq!(key(Screen { serial: String::new(), ..by_serial }), None);
    assert_eq!(key(Screen { name: r"\\.\DISPLAY1".into(), ..Screen::default() }), None);
    assert_eq!(key(Screen::remembered("tv")), None);
}

#[test]
fn the_remembered_modes_survive_a_restart_and_a_damaged_file() {
    let folder = tempfile();
    let path = folder.join(mode_cache::FILE);
    let (tv, desk) = (mode(3840, 2160, 119), mode(1920, 1080, 240));
    assert!(mode_cache::read(&path).is_empty());
    mode_cache::remember(&path, "TV", &[tv, tv]).unwrap();
    mode_cache::remember(&path, "PC", &[desk]).unwrap();
    assert_eq!(mode_cache::find(&mode_cache::read(&path), "tv"), [tv]);
    // nothing worth writing: no list, or modes that are none
    mode_cache::remember(&path, "tv", &[]).unwrap();
    mode_cache::remember(&path, "tv", &[mode(0, 0, 60)]).unwrap();
    assert_eq!(mode_cache::find(&mode_cache::read(&path), "TV"), [tv]);
    // 1.7 could leave a mode without a rate, or a negative one
    std::fs::write(&path, r#"{"TV":[{"width":3840,"height":2160,"frequency":119},{"width":800,"height":600,"frequency":-1}],"PC":7}"#)
        .unwrap();
    assert_eq!(mode_cache::find(&mode_cache::read(&path), "tv"), [tv]);
    std::fs::write(&path, "broken").unwrap();
    assert!(mode_cache::read(&path).is_empty());
    mode_cache::remember(&path, "TV", &[tv]).unwrap();
    assert_eq!(mode_cache::find(&mode_cache::read(&path), "TV"), [tv]);
    std::fs::remove_dir_all(&folder).unwrap();
}

fn tempfile() -> std::path::PathBuf {
    let folder = std::env::temp_dir().join(format!("cm-displays-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&folder);
    std::fs::create_dir_all(&folder).unwrap();
    folder
}

// ── the first suggestion ───────────────────────────────────────────────────────────────────────

fn sized(id: &str, cm: Option<(u32, u32)>, active: bool, primary: bool) -> Screen {
    Screen { monitor_id: id.into(), size_cm: cm, active, primary, ..Screen::default() }
}

#[test]
fn the_screen_to_play_on_is_guessed_from_size_and_state_alone() {
    let suggest = |screens: &[Screen]| suggest_destination(screens).map(|(s, why)| (s.monitor_id.clone(), why));
    let desk = sized("desk", Some((60, 34)), true, true);
    let is = |id: &str, why| Some((id.to_string(), why));
    assert_eq!(suggest(&[]), None);
    assert_eq!(suggest(std::slice::from_ref(&desk)), is("desk", SuggestionReason::OnlyScreen));
    assert_eq!(suggest(&[desk.clone(), sized("tv", Some((121, 68)), false, false)]), is("tv", SuggestionReason::Largest));
    assert_eq!(suggest(&[desk.clone(), sized("wall", None, false, false)]), is("wall", SuggestionReason::Standby));
    assert_eq!(suggest(&[sized("side", Some((60, 34)), true, false), desk.clone()]), is("desk", SuggestionReason::Main));
    // a remote desktop's screen, or one that is only in the settings, is no place to play
    let remote = Screen { connection: Connection::Virtual, ..sized("remote", Some((160, 90)), true, false) };
    assert_eq!(suggest(&[desk, remote, Screen::remembered("old")]), is("desk", SuggestionReason::OnlyScreen));
}
