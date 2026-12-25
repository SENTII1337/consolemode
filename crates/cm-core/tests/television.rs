//! Android TV's debugging protocol, Wake-on-LAN, and the TV settings that must survive a change of mind.

use cm_core::tv::adb::{
    self, AuthStep, CONNECT, HEADER_SIZE, MAX_PAYLOAD, MAX_SHELL_OUTPUT, OKAY, ShellOutput, VERSION, decode_header, encode,
    encode_public_key, hdmi_key, on_auth_token, parse_endpoint, restore_commands, validate_payload,
};
use cm_core::tv::{ANDROID_TV, NONE, SAMSUNG, TvControl, base64_decode, base64_encode, parse_mac, wol_packet};

// ── Android's protocol ─────────────────────────────────────────────────────────────────────────

#[test]
fn a_message_carries_its_length_checksum_and_magic_and_reads_back() {
    let banner = adb::connect_banner();
    assert_eq!(banner, b"host::\0");
    let bytes = encode(CONNECT, VERSION, MAX_PAYLOAD, &banner);
    assert_eq!(bytes.len(), HEADER_SIZE + banner.len());
    assert_eq!(&bytes[..4], b"CNXN");
    let header = decode_header(&bytes).unwrap();
    assert_eq!((header.command, header.arg0, header.arg1, header.length), (CONNECT, VERSION, MAX_PAYLOAD, banner.len()));
    assert_eq!(validate_payload(header.checksum, &bytes[HEADER_SIZE..]), Ok(()));
}

#[test]
fn a_broken_message_is_refused() {
    let good = encode(OKAY, 1, 2, b"");
    assert!(decode_header(&good[..HEADER_SIZE - 1]).is_err());
    let mut magic = good.clone();
    magic[20] ^= 0xFF;
    assert!(decode_header(&magic).is_err());
    let mut huge = good;
    huge[12..16].copy_from_slice(&(MAX_PAYLOAD + 1).to_le_bytes());
    assert!(decode_header(&huge).is_err());
    assert!(validate_payload(0, b"response").is_err());
}

#[test]
fn a_chatty_tv_cannot_fill_the_memory() {
    let mut output = ShellOutput::default();
    let packet = vec![0; MAX_PAYLOAD as usize];
    for _ in 0..MAX_SHELL_OUTPUT / packet.len() {
        output.append(&packet).unwrap();
    }
    assert!(output.append(&[1]).is_err());
    let mut output = ShellOutput::default();
    output.append(b"TV ").and(output.append(b"ready")).unwrap();
    assert_eq!(output.text(), "TV ready");
}

/// 2^k mod n, on bytes with the most significant first, the slow and obvious way.
fn power_of_two(k: u32, n: &[u8]) -> Vec<u8> {
    let mut r = vec![0u8; n.len() + 1];
    *r.last_mut().unwrap() = 1;
    let n: Vec<u8> = std::iter::once(0).chain(n.iter().copied()).collect();
    for _ in 0..k {
        let mut carry = 0;
        for b in r.iter_mut().rev() {
            let twice = *b as u16 * 2 + carry;
            *b = twice as u8;
            carry = twice >> 8;
        }
        if r >= n {
            let mut borrow = 0i16;
            for (a, b) in r.iter_mut().zip(&n).rev() {
                let d = *a as i16 - *b as i16 - borrow;
                borrow = (d < 0) as i16;
                *a = d.rem_euclid(256) as u8;
            }
        }
    }
    r.remove(0);
    r
}

#[test]
fn the_key_shown_on_the_tv_has_androids_layout() {
    // any odd 2048-bit number does: the layout is what counts
    let modulus: Vec<u8> = (0..256u32).map(|i| (i.wrapping_mul(167) + 193) as u8 | ((i == 0) as u8 * 0x80) | (i == 255) as u8).collect();
    let encoded = String::from_utf8(encode_public_key(&modulus, 65537, "ConsoleMode@PC").unwrap()).unwrap();
    let key = encoded.strip_suffix(" ConsoleMode@PC\0").unwrap();
    let raw = base64_decode(key).unwrap();
    assert_eq!(raw.len(), 524);
    let word = |at: usize| u32::from_le_bytes(raw[at..at + 4].try_into().unwrap());
    let backwards = |part: &[u8]| part.iter().rev().copied().collect::<Vec<u8>>();
    assert_eq!((word(0), word(520)), (64, 65537));
    assert_eq!(word(8).wrapping_mul(word(4)), u32::MAX, "-1 / n mod 2^32");
    assert_eq!(backwards(&raw[8..264]), modulus);
    assert_eq!(backwards(&raw[264..520]), power_of_two(4096, &modulus));

    assert!(encode_public_key(&modulus[1..], 65537, "").is_err());
    let mut even = modulus;
    even[255] &= 0xFE;
    assert!(encode_public_key(&even, 65537, "").is_err());
}

#[test]
fn the_key_is_offered_only_after_the_signature_and_once() {
    assert_eq!(on_auth_token(false, false), AuthStep::SendSignature);
    assert_eq!(on_auth_token(true, false), AuthStep::SendPublicKey);
    assert_eq!(on_auth_token(true, true), AuthStep::NotAllowed);
}

#[test]
fn an_address_may_name_its_port() {
    for (text, host, port) in [
        ("192.168.0.50", "192.168.0.50", 5555),
        (" 192.168.0.50:5556 ", "192.168.0.50", 5556),
        ("tv.lan", "tv.lan", 5555),
        ("192.168.0.50:abc", "192.168.0.50:abc", 5555),
        ("192.168.0.50:0", "192.168.0.50:0", 5555),
        ("", "", 5555),
    ] {
        assert_eq!(parse_endpoint(text), (host.to_string(), port), "{text}");
    }
}

#[test]
fn inputs_become_the_keys_of_a_tv_remote() {
    assert_eq!([1, 4, 0, 9].map(hdmi_key), [243, 246, 243, 246]);
    let tv = TvControl { hdmi_input: 2, ..TvControl::default() };
    assert_eq!(tv.input_shell(), "input keyevent 244");
    assert_eq!(TvControl { input_command: " am start x ".into(), ..tv }.input_shell(), "am start x");
}

#[test]
fn going_back_sends_the_users_command_and_then_standby() {
    assert!(restore_commands("   ", false).is_empty());
    assert_eq!(restore_commands("", true), ["input keyevent 223"]);
    assert_eq!(restore_commands(" input keyevent 3 ", false), ["input keyevent 3"]);
    assert_eq!(restore_commands("input keyevent 3", true), ["input keyevent 3", "input keyevent 223"]);
    let tv = |provider: &str| TvControl { provider: provider.into(), turn_off_on_restore: true, ..TvControl::default() };
    assert!(tv(ANDROID_TV).has_restore_step());
    // a Samsung needs its own proof, and a TV that is off in the settings gets nothing
    assert!(!tv(SAMSUNG).has_restore_step() && !tv(NONE).has_restore_step());
}

// ── waking ─────────────────────────────────────────────────────────────────────────────────────

#[test]
fn network_addresses_are_read_in_the_usual_ways() {
    for text in ["AA:BB:CC:DD:EE:FF", "aa-bb-cc-dd-ee-ff", "AABBCCDDEEFF", "aabb.ccdd.eeff"] {
        assert_eq!(parse_mac(text), Some([0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF]), "{text}");
    }
    for text in ["", "AA:BB:CC:DD:EE", "GG:BB:CC:DD:EE:FF", "+A:BB:CC:DD:EE:FF", "ąABBCCDDEEF"] {
        assert_eq!(parse_mac(text), None, "{text}");
    }
}

#[test]
fn the_magic_packet_is_six_ff_and_the_address_sixteen_times() {
    let packet = wol_packet(&[1, 2, 3, 4, 5, 6]);
    assert_eq!(packet.len(), 102);
    assert_eq!(packet[..6], [0xFF; 6]);
    assert!(packet[6..].chunks(6).all(|c| c == [1, 2, 3, 4, 5, 6]));
}

#[test]
fn base64_goes_there_and_back() {
    for (plain, text) in [("", ""), ("f", "Zg=="), ("fo", "Zm8="), ("foo", "Zm9v"), ("foobar", "Zm9vYmFy")] {
        assert_eq!(base64_encode(plain.as_bytes()), text);
        assert_eq!(base64_decode(text).as_deref(), Some(plain.as_bytes()));
    }
    assert_eq!(base64_decode("Zm9v!"), None);
}

// ── the settings ───────────────────────────────────────────────────────────────────────────────

const ONE: &str = "AA:BB:CC:11:22:33";
const OTHER: &str = "22:33:44:55:66:77";

fn reload(tv: &TvControl) -> TvControl {
    serde_json::from_str(&serde_json::to_string(tv).unwrap()).unwrap()
}

#[test]
fn nothing_is_sent_to_a_tv_until_the_user_asks_for_it() {
    let tv = TvControl::default();
    assert!(!tv.is_enabled() && !tv.has_restore_step());
    assert_eq!(tv.provider, NONE);
}

#[test]
fn an_address_stays_with_the_kind_of_tv_it_was_given_to() {
    for (kind, another) in [(SAMSUNG, ANDROID_TV), (ANDROID_TV, SAMSUNG)] {
        let mut tv = TvControl { provider: kind.into(), mac_address: ONE.into(), ..TvControl::default() };
        tv.select_provider(another);
        assert_eq!(tv.mac_address, "");
        tv.select_provider(kind);
        assert_eq!(tv.mac_address, ONE);
    }
}

#[test]
fn both_addresses_survive_switching_off_and_a_restart() {
    let mut tv =
        TvControl { provider: SAMSUNG.into(), mac_address: ONE.into(), samsung_device_id: "screen".into(), ..TvControl::default() };
    let options = cm_core::samsung::SamsungOptions { hdmi_override: 3, ..Default::default() };
    tv.set_samsung_options(options);
    tv.select_provider(ANDROID_TV);
    tv.mac_address = OTHER.into();
    tv.select_provider(NONE);
    assert_eq!(tv.mac_address, "");
    let mut tv = reload(&tv);
    tv.select_provider(SAMSUNG);
    assert_eq!((tv.mac_address.as_str(), tv.samsung_device_id.as_str(), tv.samsung_options()), (ONE, "screen", options));
    tv.select_provider(ANDROID_TV);
    assert_eq!(tv.mac_address, OTHER);
}

#[test]
fn an_address_the_user_removed_does_not_come_back() {
    let mut tv = TvControl { provider: SAMSUNG.into(), mac_address: ONE.into(), ..TvControl::default() };
    tv.select_provider(NONE);
    tv.select_provider(SAMSUNG);
    tv.mac_address.clear();
    tv.select_provider(NONE);
    tv.select_provider(SAMSUNG);
    assert_eq!(tv.mac_address, "");
}

#[test]
fn an_address_without_a_kind_goes_only_where_it_clearly_belongs() {
    let old = |samsung: &str, android: &str| TvControl {
        mac_address: ONE.into(),
        samsung_host: samsung.into(),
        host: android.into(),
        ..TvControl::default()
    };
    let chosen = |mut tv: TvControl, kind: &str| {
        tv.select_provider(kind);
        tv.mac_address
    };
    assert_eq!(chosen(old("192.168.1.50", ""), SAMSUNG), ONE);
    assert_eq!(chosen(old("192.168.1.50", ""), ANDROID_TV), "");
    assert_eq!(chosen(old("", "192.168.1.20"), ANDROID_TV), ONE);
    assert_eq!(chosen(old("192.168.1.50", "192.168.1.20"), SAMSUNG), "");
}
