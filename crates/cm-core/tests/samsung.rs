//! Samsung TVs: finding the saved one again, reading its answers, and when it may be put in standby.

use std::collections::BTreeMap;
use std::net::Ipv4Addr;

use cm_core::display::{LayoutEntry, Screen};
use cm_core::samsung::{
    PeerCertificate, SamsungOptions, SamsungTv, WakeProof, access_token, choose_automatic, find_match, is_on_link, is_powered_off,
    is_powered_on, is_source, local_host, normalize_mac, normalize_profiles, parse_reply, request_body, scan_addresses, token_candidates,
    token_file, valid_token,
};
use cm_core::tv::{SAMSUNG, TvControl, TvError};
use serde_json::{Value, json};

const HOST: &str = "192.168.1.50";
const MAC: &str = "00:11:22:33:44:55";
const CUSTOM: SamsungOptions = SamsungOptions { wake_attempts: 3, confirmation_seconds: 25, hdmi_override: 4, standby_after_wake: false };

fn ip(text: &str) -> Ipv4Addr {
    text.parse().unwrap()
}

// ── the TV's own description ───────────────────────────────────────────────────────────────────

fn info(network: &str) -> Value {
    json!({ "type": "Samsung SmartTV", "device": {
        "name": "Living room", "modelName": "QE55Q77D", "networkType": network, "wifiMac": MAC,
        "mac": "00:AA:BB:CC:DD:EE", "ip": "203.0.113.1" } })
}

fn parse(info: &Value, neighbor: Option<&str>) -> Option<SamsungTv> {
    SamsungTv::parse(&info.to_string(), ip(HOST), neighbor)
}

#[test]
fn a_tv_on_wifi_says_its_address_and_the_one_that_answered_is_kept() {
    let tv = parse(&info("wireless"), Some("02:11:22:33:44:99")).unwrap();
    assert_eq!((tv.mac.as_str(), tv.host.as_str(), tv.model.as_str()), (MAC, HOST, "QE55Q77D"));
}

#[test]
fn a_tv_on_a_cable_is_known_by_what_windows_saw_on_the_network() {
    assert_eq!(parse(&info("wired"), Some("02-11-22-33-44-99")).unwrap().mac, "02:11:22:33:44:99");
    assert_eq!(parse(&info("wired"), None).unwrap().mac, "");
    // it didn't say how it is connected: its Wi-Fi address may be the wrong one
    assert_eq!(parse(&info(""), None).unwrap().mac, "");
    let mut broken = info("wireless");
    broken["device"]["wifiMac"] = "invalid".into();
    assert_eq!(parse(&broken, Some("02:11:22:33:44:99")).unwrap().mac, "02:11:22:33:44:99");
}

#[test]
fn names_are_shown_the_way_the_user_wrote_them() {
    let named = |name: &str| {
        let mut tv = info("wireless");
        tv["device"]["name"] = name.into();
        parse(&tv, None).unwrap().name
    };
    assert_eq!(named("55&quot; QLED"), "55\" QLED");
    assert_eq!(named("55&amp;quot; QLED"), "55&quot; QLED");
    assert_eq!(named("TV\n\u{7}room"), "TVroom");
    assert_eq!(named(""), "QE55Q77D");
}

#[test]
fn only_a_samsung_tv_with_a_model_is_one() {
    for answer in ["", "{}", "[]", "not json", r#"{"type":"Samsung SmartTV","device":{}}"#, r#"{"type":"Samsung SmartTV","device":7}"#] {
        assert_eq!(SamsungTv::parse(answer, ip(HOST), None), None, "{answer}");
    }
    let mut printer = info("wired");
    printer["type"] = "Samsung Printer".into();
    assert_eq!(parse(&printer, None), None);
}

#[test]
fn an_id_that_cannot_be_trusted_is_no_tv() {
    let with = |id: Value| {
        let mut tv = info("wireless");
        tv["device"]["id"] = id;
        parse(&tv, None).map(|t| t.device_id)
    };
    assert_eq!(with(" uuid:one ".into()).as_deref(), Some("uuid:one"));
    assert_eq!(with(Value::Null).as_deref(), Some(""));
    for bad in [json!(7), json!("a\nb"), json!("x".repeat(257)), json!({})] {
        assert_eq!(with(bad.clone()), None, "{bad}");
    }
}

// ── which one it is ────────────────────────────────────────────────────────────────────────────

fn tv(host: &str, mac: &str, id: &str) -> SamsungTv {
    SamsungTv { host: host.into(), name: host.into(), model: "Q77D".into(), mac: mac.into(), device_id: id.into() }
}

#[test]
fn addresses_that_name_no_single_device_are_never_saved() {
    for text in ["", "not-a-mac", "00:00:00:00:00:00", "FF:FF:FF:FF:FF:FF", "01:11:22:33:44:55", "00:11:22:33:44", "zł:11:22:33:44"] {
        assert_eq!(normalize_mac(text), "", "{text}");
    }
    for text in ["00:11:22:33:44:55", "00-11-22-33-44-55", " 0011.2233.4455 ", "001122334455"] {
        assert_eq!(normalize_mac(text), MAC, "{text}");
    }
}

#[test]
fn two_tvs_are_asked_about_and_the_saved_one_is_found_at_its_new_address() {
    let found = [tv("192.168.1.60", MAC, ""), tv("192.168.1.70", "00:11:22:33:44:66", "")];
    let host = |tvs: &[SamsungTv], host: &str, mac: &str| choose_automatic(tvs, host, mac, "").map(|t| t.host.clone());
    assert_eq!(host(&found, "", ""), None);
    assert_eq!(host(&found, HOST, "00-11-22-33-44-55").as_deref(), Some("192.168.1.60"));
    // another TV sits at the saved address now
    assert_eq!(host(&found, "192.168.1.60", "00:11:22:33:44:99"), None);
    assert_eq!(host(&found, "192.168.1.70", "").as_deref(), Some("192.168.1.70"));
    assert_eq!(host(&found, "192.168.1.118", ""), None);
    assert_eq!(host(&found[..1], "", "").as_deref(), Some("192.168.1.60"));
    assert_eq!(host(&found[..1], "192.168.1.118", ""), None);
    assert_eq!(host(&found[..1], "", "incomplete"), None);
}

#[test]
fn its_id_counts_for_more_than_its_address_and_two_answers_are_none() {
    let found = [tv("192.168.1.60", MAC, "one"), tv("192.168.1.61", MAC, "two")];
    assert_eq!(find_match(&found, "", "two").map(|t| t.host.as_str()), Some("192.168.1.61"));
    assert_eq!(find_match(&found, MAC, "three"), None);
    assert_eq!(find_match(&found, MAC, ""), None);
    assert_eq!(choose_automatic(&found, "192.168.1.60", MAC, "three"), None);
}

#[test]
fn only_the_home_network_is_ever_contacted() {
    for good in ["192.168.1.50", " 10.0.0.7 ", "172.16.0.1"] {
        assert!(local_host(good).is_some(), "{good}");
    }
    for bad in [
        "",
        "8.8.8.8",
        "127.0.0.1",
        "239.255.255.250",
        "255.255.255.255",
        "::1",
        "https://example.com/",
        "192.168.1.5:8002",
        "192.168.1",
        "tv.lan",
    ] {
        assert_eq!(local_host(bad), None, "{bad}");
    }
}

#[test]
fn a_small_network_is_asked_whole_without_this_pc_or_the_broadcast() {
    let (own, mask) = (ip("192.168.1.5"), ip("255.255.255.248"));
    let asked: Vec<String> = scan_addresses(own, mask).map(|a| a.to_string()).collect();
    assert_eq!(asked, ["192.168.1.1", "192.168.1.2", "192.168.1.3", "192.168.1.4", "192.168.1.6"]);
    assert!(!is_on_link(ip("192.168.2.1"), own, mask));
    assert!(!is_on_link(ip("192.168.1.7"), own, mask));
}

#[test]
fn a_large_network_is_asked_only_around_this_pc() {
    let (own, mask) = (ip("10.2.3.4"), ip("255.255.0.0"));
    assert_eq!(scan_addresses(own, mask).count(), 253);
    assert!(is_on_link(ip("10.2.9.4"), own, mask));
    assert!(!is_on_link(ip("10.3.9.4"), own, mask));
}

// ── options per TV ─────────────────────────────────────────────────────────────────────────────

fn settings(device_id: &str, options: SamsungOptions) -> TvControl {
    let mut tv = TvControl {
        provider: SAMSUNG.into(),
        samsung_host: HOST.into(),
        mac_address: MAC.into(),
        samsung_device_id: device_id.into(),
        ..TvControl::default()
    };
    tv.set_samsung_options(options);
    tv
}

#[test]
fn options_follow_the_tv_and_not_its_address() {
    let saved = serde_json::to_string(&settings("one", CUSTOM)).unwrap();
    let mut tv: TvControl = serde_json::from_str(&saved).unwrap();
    tv.samsung_host = "192.168.1.101".into();
    tv.mac_address = "00:11:22:33:44:66".into();
    assert_eq!(tv.samsung_options(), CUSTOM);
    assert!(tv.samsung_profiles.keys().all(|k| k.len() == 64 && !k.contains("one")), "the id itself is never written");
    tv.samsung_device_id = "other".into();
    assert_eq!(tv.samsung_options(), SamsungOptions::default());
    tv.samsung_device_id = "one".into();
    tv.set_samsung_options(SamsungOptions::default());
    assert!(tv.samsung_profiles.is_empty(), "the defaults are never written");
}

#[test]
fn options_out_of_range_fall_back_to_the_defaults() {
    let wild = SamsungOptions { wake_attempts: 500, confirmation_seconds: 300, hdmi_override: 9, standby_after_wake: false };
    assert!(settings("one", wild).samsung_profiles.is_empty());
    let by_hand = settings("one", CUSTOM).samsung_profiles.into_keys().map(|k| (k, wild)).collect();
    let tv = TvControl { samsung_profiles: by_hand, ..settings("one", SamsungOptions::default()) };
    assert_eq!(tv.samsung_options(), SamsungOptions::default());
    assert!(normalize_profiles(BTreeMap::from([("raw-name".to_string(), CUSTOM)])).is_empty());
}

#[test]
fn a_tv_without_id_or_address_keeps_no_options_and_never_standby() {
    let standby = SamsungOptions { standby_after_wake: true, ..SamsungOptions::default() };
    assert!(!settings("", standby).samsung_options().standby_after_wake);
    let mut tv = TvControl { mac_address: "bogus".into(), ..TvControl::default() };
    tv.set_samsung_options(CUSTOM);
    assert!(tv.samsung_profiles.is_empty());
}

#[test]
fn only_so_many_tvs_are_remembered_and_the_one_in_use_is_among_them() {
    let mut tv = TvControl::default();
    for i in 0..80 {
        tv.samsung_device_id = format!("tv-{i}");
        tv.set_samsung_options(CUSTOM);
        assert_eq!(tv.samsung_options(), CUSTOM, "tv-{i}");
    }
    assert_eq!(tv.samsung_profiles.len(), 32);
}

#[test]
fn the_same_tv_keeps_its_options_when_it_starts_to_say_its_id() {
    let mut saved = settings("", CUSTOM);
    saved.select_samsung(&tv("192.168.1.77", MAC, "one"));
    assert_eq!((saved.samsung_host.as_str(), saved.samsung_device_id.as_str()), ("192.168.1.77", "one"));
    assert_eq!(saved.samsung_options(), CUSTOM);
    // this time the network didn't say its address
    saved.select_samsung(&tv("192.168.1.78", "", "one"));
    assert_eq!(saved.mac_address, MAC);
    // another TV brings nothing along
    saved.select_samsung(&tv("192.168.1.79", "00:11:22:33:44:66", "two"));
    assert_eq!((saved.mac_address.as_str(), saved.samsung_device_id.as_str()), ("00:11:22:33:44:66", "two"));
    assert_eq!(saved.samsung_options(), SamsungOptions::default());
}

// ── the pairing token ──────────────────────────────────────────────────────────────────────────

#[test]
fn a_token_belongs_to_one_tv_and_its_file_gives_nothing_away() {
    let one = token_file(MAC, "one");
    assert_eq!(one, token_file("00:11:22:33:44:66", " one "));
    assert_ne!(one, token_file(MAC, "two"));
    assert_ne!(one, token_file(MAC, ""));
    assert!(!token_file(MAC, "").contains("11"), "the address itself is not in the name: {}", token_file(MAC, ""));
}

#[test]
fn the_token_is_looked_for_under_its_newest_name_first_and_once_under_each() {
    let before = settings("", SamsungOptions::default());
    let mut now = before.clone();
    now.select_samsung(&tv("192.168.1.77", MAC, "one"));
    let names = token_candidates(&before, &now);
    assert_eq!(names[..2], [token_file(MAC, "one"), token_file(MAC, "")]);
    assert_eq!(names.len(), 4, "{names:?}");
}

#[test]
fn a_token_is_plain_text_of_a_sane_length() {
    assert!(valid_token("abc-123"));
    for bad in ["", "  ", "a\nb", &"x".repeat(4097)] {
        assert!(!valid_token(bad));
    }
}

// ── its answers ────────────────────────────────────────────────────────────────────────────────

#[test]
fn a_request_carries_the_token_only_once_there_is_one() {
    let body = |text: String| serde_json::from_str::<Value>(&text).unwrap();
    let pairing = body(request_body(1, "createAccessToken", None, None));
    assert_eq!(pairing, json!({ "jsonrpc": "2.0", "id": 1, "method": "createAccessToken" }));
    let input = body(request_body(2, "inputSourceControl", Some("t\"1"), Some(("inputSource", "HDMI3"))));
    assert_eq!(input["params"], json!({ "AccessToken": "t\"1", "inputSource": "HDMI3" }));
}

fn reply(status: u32, body: &str) -> Result<Value, cm_core::samsung::CallError> {
    parse_reply(status, body, 1, "inputSourceControl")
}

#[test]
fn an_answer_is_read_with_its_id_as_number_or_text_or_without_one() {
    for id in [r#","id":1"#, r#","id":"1""#, ""] {
        let result = reply(200, &format!(r#"{{"result":{{"AccessToken":"token"}}{id}}}"#)).unwrap();
        assert_eq!(access_token(&result).as_deref(), Some("token"));
    }
    let on = reply(200, r#"{"id":1,"result":{"power":"powerOn","inputSource":"hdmi3"}}"#).unwrap();
    assert!(is_powered_on(&on) && !is_powered_off(&on) && is_source(&on, 3) && !is_source(&on, 2));
}

#[test]
fn an_answer_to_something_else_or_one_that_repeats_itself_is_none() {
    for body in [
        "",
        "[]",
        "not json",
        r#"{"id":1}"#,
        r#"{"result":{"AccessToken":"token"},"id":"wrong"}"#,
        r#"{"result":{"AccessToken":"token"},"id":"2"}"#,
        r#"{"id":999,"error":{"code":-32002}}"#,
        r#"{"id":2,"id":1,"result":{"AccessToken":"test"}}"#,
        r#"{"result":{"AccessToken":"one","AccessToken":"two"}}"#,
        r#"{"id":1,"error":{"code":-32002,"code":-32010}}"#,
    ] {
        let failed = reply(200, body).unwrap_err();
        assert!(!failed.transient && !failed.rejected && matches!(failed.error, TvError::Other(_)), "{body}: {failed:?}");
    }
    let odd = reply(200, r#"{"result":{"AccessToken":"bad\ninput"}}"#).unwrap();
    assert_eq!(access_token(&odd), None);
}

#[test]
fn a_refused_token_asks_for_pairing_and_a_starting_tv_is_asked_again() {
    for (status, body) in
        [(401, ""), (403, "<html>"), (400, r#"{"id":1,"error":{"code":-32010}}"#), (200, r#"{"id":1,"error":{"code":-32700}}"#)]
    {
        let failed = reply(status, body).unwrap_err();
        assert!(failed.rejected && !failed.transient && failed.error == TvError::SamsungPairRequired, "{status} {body}: {failed:?}");
    }
    for code in [-32002, -32003] {
        assert!(reply(200, &format!(r#"{{"id":1,"error":{{"code":{code}}}}}"#)).unwrap_err().transient);
    }
    for (status, body) in [(400, ""), (502, "<html>Bad gateway</html>"), (500, r#"{"id":1,"result":{}}"#)] {
        let failed = reply(status, body).unwrap_err();
        assert!(!failed.transient && !failed.rejected, "{status} {body}: {failed:?}");
    }
}

#[test]
fn a_tv_that_cannot_do_it_says_which_part() {
    let unsupported = r#"{"id":1,"error":{"code":-32601}}"#;
    assert_eq!(reply(200, unsupported).unwrap_err().error, TvError::SamsungInputUnsupported);
    assert_eq!(parse_reply(200, unsupported, 1, "powerControl").unwrap_err().error, TvError::SamsungPowerUnconfirmed);
    // some firmware puts the code at the top
    assert_eq!(reply(200, r#"{"id":1,"code":-32001,"message":"x"}"#).unwrap_err().error, TvError::SamsungInputUnsupported);
}

#[test]
fn the_certificate_seen_first_is_the_only_one_in_a_session() {
    let (a, b) = ("A".repeat(64), "B".repeat(64));
    let peer = PeerCertificate::default();
    assert!(!peer.accept("bogus"));
    assert_eq!(peer.fingerprint(), None);
    assert!(peer.accept(&a) && !peer.accept(&b) && peer.accept(&a));
    assert!(!PeerCertificate::expecting(&a).accept(&b));
}

// ── standby ────────────────────────────────────────────────────────────────────────────────────

fn screen(id: &str, input: u8, path: &str) -> Screen {
    Screen {
        name: r"\\.\DISPLAY1".into(),
        device_path: path.into(),
        hardware_id: "SAM1234".into(),
        monitor_id: id.into(),
        active: true,
        primary: true,
        hdmi_input: Some(input),
        layout: Some(LayoutEntry { width: 1920, height: 1080, position: Some((0, 0)), ..LayoutEntry::default() }),
        ..Screen::default()
    }
}

fn with_standby() -> TvControl {
    settings("stable-id", SamsungOptions { standby_after_wake: true, ..SamsungOptions::default() })
}

fn proof(tv: &TvControl, id: &str, fingerprint: Option<&str>, woken: bool) -> Option<WakeProof> {
    WakeProof::new(tv, "display", id, fingerprint.map(str::to_string), 3, woken)
}

#[test]
fn standby_needs_the_users_wish_a_tv_this_session_woke_and_who_it_is() {
    let peer = "A".repeat(64);
    assert!(proof(&with_standby(), "stable-id", Some(&peer), true).is_some());
    assert!(proof(&settings("stable-id", CUSTOM), "stable-id", Some(&peer), true).is_none());
    assert!(proof(&with_standby(), "stable-id", Some(&peer), false).is_none());
    assert!(proof(&with_standby(), "other", Some(&peer), true).is_none());
    assert!(proof(&with_standby(), "stable-id", None, true).is_none());
    assert!(proof(&with_standby(), "stable-id", Some("short"), true).is_none());
    assert!(proof(&TvControl { samsung_device_id: String::new(), ..with_standby() }, "", Some(&peer), true).is_none());
    assert!(proof(&TvControl { samsung_host: "8.8.8.8".into(), ..with_standby() }, "stable-id", Some(&peer), true).is_none());
}

#[test]
fn standby_waits_for_the_right_screen_and_for_the_desktop_elsewhere() {
    let mut proof = proof(&with_standby(), "stable-id", Some(&"A".repeat(64)), true).unwrap();
    assert!(!proof.still_valid(&with_standby()));
    proof.arm(&screen("other", 3, ""));
    assert!(!proof.still_valid(&with_standby()));
    proof.arm(&screen("display", 2, ""));
    assert!(!proof.still_valid(&with_standby()));
    proof.arm(&screen("display", 3, ""));
    assert!(proof.still_valid(&with_standby()));

    let (desk, game) = (screen("desk", 1, ""), screen("display", 3, ""));
    assert!(proof.desktop_is_back(std::slice::from_ref(&desk)));
    assert!(!proof.desktop_is_back(&[]));
    assert!(!proof.desktop_is_back(std::slice::from_ref(&game)));
    assert!(!proof.desktop_is_back(&[desk.clone(), game]), "two main screens prove nothing");
    let unnamed = Screen { hardware_id: String::new(), ..screen("", 1, "") };
    assert!(!proof.desktop_is_back(&[unnamed]));

    proof.arm(&screen("display", 3, "same-connector"));
    assert!(!proof.desktop_is_back(&[screen("new-id", 1, "SAME-CONNECTOR")]), "the TV under another name");
    assert!(proof.desktop_is_back(&[screen("desk", 1, "other-connector")]));
}

#[test]
fn standby_is_off_once_the_settings_name_another_tv() {
    let mut proof = proof(&with_standby(), "stable-id", Some(&"A".repeat(64)), true).unwrap();
    proof.arm(&screen("display", 3, ""));
    assert!(!proof.still_valid(&TvControl { samsung_host: "192.168.1.51".into(), ..with_standby() }));
    assert!(!proof.still_valid(&settings("stable-id", CUSTOM)));
    assert!(proof.is_same_tv(&tv(HOST, "", "stable-id")));
    assert!(!proof.is_same_tv(&tv(HOST, "", "other")));
}
