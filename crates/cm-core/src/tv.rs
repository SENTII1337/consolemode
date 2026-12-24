//! Televisions: turning one on, switching it to this PC's HDMI input, and the way back.
//!
//! Here are the settings (`tv` in config.json), Android TV's debugging protocol, the Wake-on-LAN packet
//! and the time limits. Samsung's own protocol is [`crate::samsung`]; sockets, keys and secrets are in
//! `cm_platform::tv`.

use std::collections::BTreeMap;
use std::time::Duration;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};

use crate::samsung::SamsungOptions;

pub const NONE: &str = "none";
pub const ANDROID_TV: &str = "androidTv";

pub const SAMSUNG: &str = "samsungWol";

/// The `tv` block of config.json, with the names Console Mode 1.7 writes.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct TvControl {
    pub samsung_host: String,
    pub samsung_device_id: String,
    /// Options per TV, keyed by the hash of its identity (see [`crate::samsung`]).
    pub samsung_profiles: BTreeMap<String, SamsungOptions>,
    /// [`NONE`], [`ANDROID_TV`] or [`SAMSUNG`].
    pub provider: String,
    /// The Android TV's IP address or host name, optionally with ":port".
    pub host: String,
    /// For Wake-on-LAN, of the TV in use. Empty: don't send it.
    pub mac_address: String,
    /// The addresses of the TVs not in use, so changing the kind of TV back needs no typing.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub samsung_mac_address: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub android_mac_address: Option<String>,
    /// HDMI input the PC is plugged into (1-4).
    pub hdmi_input: i32,
    /// Shell command that switches to the PC's input, for TVs that ignore the HDMI key codes.
    pub input_command: String,
    /// Put the TV in standby after the desk is restored.
    pub turn_off_on_restore: bool,
    /// Shell command sent when the desk is back, before standby (Home screen, another input).
    pub restore_command: String,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl Default for TvControl {
    fn default() -> Self {
        Self {
            samsung_host: String::new(),
            samsung_device_id: String::new(),
            samsung_profiles: BTreeMap::new(),
            provider: NONE.into(),
            host: String::new(),
            mac_address: String::new(),
            samsung_mac_address: None,
            android_mac_address: None,
            hdmi_input: 1,
            input_command: String::new(),
            turn_off_on_restore: false,
            restore_command: String::new(),
            other: Map::new(),
        }
    }
}

impl TvControl {
    pub fn is_enabled(&self) -> bool {
        self.provider == ANDROID_TV || self.provider == SAMSUNG
    }

    /// Something to send an Android TV when going back to the PC. A Samsung goes to standby only with
    /// the proof this session collected (see [`crate::samsung::WakeProof`]).
    pub fn has_restore_step(&self) -> bool {
        self.provider == ANDROID_TV && (self.turn_off_on_restore || !self.restore_command.trim().is_empty())
    }

    /// What the session start sends after waking the TV: the user's command, else the HDMI key.
    pub fn input_shell(&self) -> String {
        if self.input_command.trim().is_empty() {
            format!("input keyevent {}", hdmi_key(self.hdmi_input))
        } else {
            self.input_command.trim().to_string()
        }
    }

    /// Changes the kind of TV, keeping each one's own network address.
    pub fn select_provider(&mut self, provider: &str) {
        if provider == self.provider {
            return;
        }
        let current = self.mac_address.clone();
        match self.provider.as_str() {
            SAMSUNG => self.samsung_mac_address = Some(current),
            ANDROID_TV => self.android_mac_address = Some(current),
            // an older file may hold an address without saying whose: only an unambiguous one is kept
            _ if !current.is_empty() => match (self.samsung_host.is_empty() && self.samsung_device_id.is_empty(), self.host.is_empty()) {
                (false, true) => {
                    self.samsung_mac_address.get_or_insert(current);
                }
                (true, false) => {
                    self.android_mac_address.get_or_insert(current);
                }
                _ => {}
            },
            _ => {}
        }
        self.mac_address = match provider {
            SAMSUNG => self.samsung_mac_address.clone(),
            ANDROID_TV => self.android_mac_address.clone(),
            _ => None,
        }
        .unwrap_or_default();
        self.provider = provider.into();
    }
}

// ── time limits ────────────────────────────────────────────────────────────────────────────────

/// Session start: enough for a TV waking from deep standby (Wake-on-LAN) to answer.
pub const START_TIMEOUT: Duration = Duration::from_secs(30);
/// Going back to the PC.
pub const STOP_TIMEOUT: Duration = Duration::from_secs(15);
/// A test from the settings.
pub const TEST_TIMEOUT: Duration = Duration::from_secs(90);
/// In a test: time to press "Allow" on the TV the first time.
pub const PAIRING_TIMEOUT: Duration = Duration::from_secs(60);
/// Session start: a TV that still asks to allow this PC gets this long.
pub const START_APPROVAL: Duration = Duration::from_secs(10);
pub const RESTORE_APPROVAL: Duration = Duration::from_secs(5);
/// One TCP connect attempt.
pub const CONNECT_TIMEOUT: Duration = Duration::from_secs(3);
/// The TV's answer to our CNXN / signature, before any "Allow" prompt.
pub const HANDSHAKE_TIMEOUT: Duration = Duration::from_secs(5);
/// After the magic packet: how long the TV may take to bring its network up, and the pause between tries.
pub const WAKE_WAIT: Duration = Duration::from_secs(20);
pub const WAKE_RETRY: Duration = Duration::from_secs(2);
/// Right after waking, some TVs drop the input key while the launcher loads.
pub const AFTER_WAKE: Duration = Duration::from_millis(1500);
/// Between the user's going-back command and standby, or the TV may drop the second while it switches.
pub const BETWEEN_RESTORE_COMMANDS: Duration = Duration::from_millis(1000);

/// How far turning a TV on got, for the settings page.
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
pub enum TvStage {
    /// Wake-on-LAN went out.
    Waking,
    Found,
    /// Its remote control answers.
    Connected,
    On,
    Input,
}

/// How much the TV said about it.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Answer {
    #[default]
    Heard,
    /// It confirms that it shows this HDMI input.
    Input(u8),
    /// Nothing: only the packet that wakes it went out, because there is no address to ask at.
    Silence,
}

/// What turning a TV on found out.
#[derive(Default)]
pub struct TurnedOn {
    pub answer: Answer,
    /// The known TV has a new address: these are its settings now.
    pub settings: Option<TvControl>,
    pub proof: Option<crate::samsung::WakeProof>,
}

/// Why talking to the TV failed. The app turns each into a message for the user.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum TvError {
    NotConfigured,
    HostMissing,
    /// Nobody answered at this host (also after Wake-on-LAN).
    Unreachable(String),
    /// The TV didn't accept this PC's key.
    NotAllowed,
    /// The TV only speaks "Wireless debugging" (TLS pairing).
    TlsUnsupported,
    /// The whole step took longer than its timeout.
    TimedOut,
    /// The user went back to the desktop meanwhile.
    Cancelled,
    /// No Samsung TV on this network matches the saved one.
    SamsungNotFound,
    SamsungMacInvalid,
    /// "IP remote" is off on the TV, or it isn't on the network yet.
    SamsungUnavailable,
    /// The TV wants this PC to be paired (again).
    SamsungPairRequired,
    SamsungPowerUnconfirmed,
    SamsungInputUnsupported,
    SamsungInputUnconfirmed(u8),
    /// The screen's EDID doesn't say which HDMI input it is on.
    SamsungInputUnknown,
    /// Anything else (a broken packet…), for the log and the "could not talk" message.
    Other(String),
}

impl TvError {
    /// For the log (Portuguese, never secrets).
    pub fn describe(&self) -> String {
        match self {
            TvError::NotConfigured => "nenhum controle de TV escolhido".into(),
            TvError::HostMissing => "sem endereço da TV".into(),
            TvError::Unreachable(h) => format!("a TV em {h} não respondeu"),
            TvError::NotAllowed => "a TV não autorizou este PC".into(),
            TvError::TlsUnsupported => "a TV só aceita depuração sem fio (TLS)".into(),
            TvError::TimedOut => "tempo esgotado".into(),
            TvError::Cancelled => "cancelado".into(),
            TvError::SamsungNotFound => "TV Samsung salva não encontrada na rede".into(),
            TvError::SamsungMacInvalid => "endereço MAC da TV Samsung inválido".into(),
            TvError::SamsungUnavailable => "controle por IP da TV Samsung indisponível".into(),
            TvError::SamsungPairRequired => "a TV Samsung pede um novo pareamento".into(),
            TvError::SamsungPowerUnconfirmed => "a TV Samsung não confirmou que ligou".into(),
            TvError::SamsungInputUnsupported => "a TV Samsung não aceita a troca de entrada".into(),
            TvError::SamsungInputUnconfirmed(n) => format!("a TV Samsung não confirmou a entrada HDMI {n}"),
            TvError::SamsungInputUnknown => "entrada HDMI da TV Samsung desconhecida".into(),
            TvError::Other(e) => e.clone(),
        }
    }
}

// ── Android's debugging protocol ───────────────────────────────────────────────────────────────

pub mod adb {
    pub const CONNECT: u32 = 0x4e58_4e43; // CNXN
    pub const AUTH: u32 = 0x4854_5541; // AUTH
    pub const OPEN: u32 = 0x4e45_504f; // OPEN
    pub const OKAY: u32 = 0x5941_4b4f; // OKAY
    pub const CLOSE: u32 = 0x4553_4c43; // CLSE
    pub const WRITE: u32 = 0x4554_5257; // WRTE
    pub const START_TLS: u32 = 0x534c_5453; // STLS

    pub const AUTH_TOKEN: u32 = 1;
    pub const AUTH_SIGNATURE: u32 = 2;
    pub const AUTH_RSA_PUBLIC_KEY: u32 = 3;

    /// The version with the payload checksum, which every device still accepts.
    pub const VERSION: u32 = 0x0100_0000;
    pub const MAX_PAYLOAD: u32 = 256 * 1024;
    pub const MAX_SHELL_OUTPUT: usize = 1024 * 1024;
    pub const HEADER_SIZE: usize = 24;
    pub const DEFAULT_PORT: u16 = 5555;

    // android.view.KeyEvent codes
    pub const KEY_HOME: i32 = 3;
    pub const KEY_SLEEP: i32 = 223;
    pub const KEY_WAKE_UP: i32 = 224;
    pub const KEY_TV_INPUT_HDMI_1: i32 = 243;

    #[derive(Clone, Debug, PartialEq, Eq)]
    pub struct Message {
        pub command: u32,
        pub arg0: u32,
        pub arg1: u32,
        pub data: Vec<u8>,
    }

    /// A decoded header: the payload that follows is `length` bytes with this checksum.
    #[derive(Clone, Copy, Debug, PartialEq, Eq)]
    pub struct Header {
        pub command: u32,
        pub arg0: u32,
        pub arg1: u32,
        pub length: usize,
        pub checksum: u32,
    }

    pub fn checksum(data: &[u8]) -> u32 {
        data.iter().fold(0u32, |s, b| s.wrapping_add(*b as u32))
    }

    pub fn encode(command: u32, arg0: u32, arg1: u32, data: &[u8]) -> Vec<u8> {
        let mut out = Vec::with_capacity(HEADER_SIZE + data.len());
        for v in [command, arg0, arg1, data.len() as u32, checksum(data), command ^ 0xFFFF_FFFF] {
            out.extend_from_slice(&v.to_le_bytes());
        }
        out.extend_from_slice(data);
        out
    }

    fn u32_at(b: &[u8], at: usize) -> u32 {
        u32::from_le_bytes([b[at], b[at + 1], b[at + 2], b[at + 3]])
    }

    pub fn decode_header(header: &[u8]) -> Result<Header, String> {
        if header.len() < HEADER_SIZE {
            return Err("ADB: cabeçalho curto".into());
        }
        let command = u32_at(header, 0);
        if u32_at(header, 20) != command ^ 0xFFFF_FFFF {
            return Err("ADB: cabeçalho inválido".into());
        }
        let length = u32_at(header, 12);
        if length > MAX_PAYLOAD {
            return Err("ADB: mensagem grande demais".into());
        }
        Ok(Header { command, arg0: u32_at(header, 4), arg1: u32_at(header, 8), length: length as usize, checksum: u32_at(header, 16) })
    }

    pub fn validate_payload(expected: u32, data: &[u8]) -> Result<(), String> {
        if checksum(data) == expected { Ok(()) } else { Err("ADB: checksum do pacote inválido".into()) }
    }

    /// "host::" banner sent with CNXN.
    pub fn connect_banner() -> Vec<u8> {
        b"host::\0".to_vec()
    }

    pub fn shell_service(command: &str) -> Vec<u8> {
        format!("shell:{command}\0").into_bytes()
    }

    /// Key code for "HDMI n" (1-4).
    pub fn hdmi_key(input: i32) -> i32 {
        KEY_TV_INPUT_HDMI_1 + input.clamp(1, 4) - 1
    }

    /// "host" or "host:port" (default 5555).
    pub fn parse_endpoint(value: &str) -> (String, u16) {
        let text = value.trim();
        if let Some(colon) = text.rfind(':') {
            if colon > 0 && text.find(':') == Some(colon) {
                if let Ok(port) = text[colon + 1..].parse::<u16>() {
                    if port > 0 {
                        return (text[..colon].to_string(), port);
                    }
                }
            }
        }
        (text.to_string(), DEFAULT_PORT)
    }

    /// What the TV gets when the desk comes back: the user's command first (the
    /// TV's Home screen, another HDMI input…), then standby if that is on. Empty: nothing to send.
    pub fn restore_commands(restore_command: &str, standby: bool) -> Vec<String> {
        let mut v = Vec::new();
        if !restore_command.trim().is_empty() {
            v.push(restore_command.trim().to_string());
        }
        if standby {
            v.push(format!("input keyevent {KEY_SLEEP}"));
        }
        v
    }

    /// Android's RSAPublicKey struct (android_pubkey_encode), base64, then " comment" and a NUL:
    /// what the TV shows in "Allow debugging from this computer?". `modulus`: 256 bytes, big endian.
    pub fn encode_public_key(modulus: &[u8], exponent: u32, comment: &str) -> Result<Vec<u8>, String> {
        if modulus.len() != 256 {
            return Err("ADB: a chave precisa ser RSA-2048".into());
        }
        // little-endian 32-bit words of n
        let n: Vec<u32> = (0..64)
            .map(|i| {
                let at = 256 - 4 * (i + 1);
                u32::from_be_bytes([modulus[at], modulus[at + 1], modulus[at + 2], modulus[at + 3]])
            })
            .collect();
        if n[0] & 1 == 0 {
            return Err("ADB: módulo par".into());
        }
        // Newton's iteration for the inverse of an odd number mod 2^32
        let n0 = n[0];
        let mut inv = n0;
        for _ in 0..5 {
            inv = inv.wrapping_mul(2u32.wrapping_sub(n0.wrapping_mul(inv)));
        }
        let n0_inv = 0u32.wrapping_sub(inv);
        let rr = two_pow_mod(4096, &n);

        let mut buf = Vec::with_capacity(524);
        buf.extend_from_slice(&64u32.to_le_bytes());
        buf.extend_from_slice(&n0_inv.to_le_bytes());
        for w in &n {
            buf.extend_from_slice(&w.to_le_bytes());
        }
        for w in &rr {
            buf.extend_from_slice(&w.to_le_bytes());
        }
        buf.extend_from_slice(&exponent.to_le_bytes());
        Ok(format!("{} {comment}\0", super::base64_encode(&buf)).into_bytes())
    }

    /// 2^e mod n (n: little-endian words, top word non-zero) by doubling: r < n, so 2r < 2n and one
    /// subtraction keeps it reduced.
    fn two_pow_mod(e: u32, n: &[u32]) -> Vec<u32> {
        let mut r = vec![0u32; n.len()];
        r[0] = 1;
        if n.len() == 1 && n[0] == 1 {
            return vec![0];
        }
        for _ in 0..e {
            let mut carry = 0u32;
            for w in r.iter_mut() {
                let next = *w >> 31;
                *w = (*w << 1) | carry;
                carry = next;
            }
            if carry == 1 || !less(&r, n) {
                sub(&mut r, n);
            }
        }
        r
    }

    fn less(a: &[u32], b: &[u32]) -> bool {
        for i in (0..a.len()).rev() {
            if a[i] != b[i] {
                return a[i] < b[i];
            }
        }
        false
    }

    fn sub(a: &mut [u32], b: &[u32]) {
        let mut borrow = 0u64;
        for i in 0..a.len() {
            let d = (a[i] as u64).wrapping_sub(b[i] as u64).wrapping_sub(borrow);
            a[i] = d as u32;
            borrow = (d >> 63) & 1;
        }
    }

    /// Output of a remote shell command, bounded so a chatty TV can't fill the memory.
    #[derive(Default)]
    pub struct ShellOutput {
        bytes: Vec<u8>,
    }

    impl ShellOutput {
        pub fn append(&mut self, data: &[u8]) -> Result<(), String> {
            if data.len() > MAX_SHELL_OUTPUT - self.bytes.len() {
                return Err("ADB: saída do comando excede o limite de 1 MiB".into());
            }
            self.bytes.extend_from_slice(data);
            Ok(())
        }
        pub fn text(&self) -> String {
            String::from_utf8_lossy(&self.bytes).into_owned()
        }
    }

    /// What the client does with one AUTH token from the TV.
    #[derive(Clone, Copy, Debug, PartialEq, Eq)]
    pub enum AuthStep {
        SendSignature,
        SendPublicKey,
        NotAllowed,
    }

    pub fn on_auth_token(sent_signature: bool, sent_public_key: bool) -> AuthStep {
        if !sent_signature {
            AuthStep::SendSignature
        } else if !sent_public_key {
            AuthStep::SendPublicKey
        } else {
            AuthStep::NotAllowed
        }
    }
}

pub use adb::hdmi_key;

// ── Wake-on-LAN ────────────────────────────────────────────────────────────────────────────────

/// Accepts AA:BB:CC:DD:EE:FF, AA-BB-CC-DD-EE-FF, AABB.CCDD.EEFF or AABBCCDDEEFF.
pub fn parse_mac(text: &str) -> Option<[u8; 6]> {
    let hex: String = text.trim().chars().filter(|c| !matches!(c, ':' | '-' | '.')).collect();
    if hex.len() != 12 || !hex.is_ascii() {
        return None;
    }
    let mut mac = [0u8; 6];
    for (i, b) in mac.iter_mut().enumerate() {
        *b = u8::from_str_radix(&hex[i * 2..i * 2 + 2], 16).ok()?;
    }
    Some(mac)
}

/// The "magic packet": 6 × 0xFF, then the MAC 16 times.
pub fn wol_packet(mac: &[u8; 6]) -> Vec<u8> {
    let mut p = vec![0xFF; 6];
    for _ in 0..16 {
        p.extend_from_slice(mac);
    }
    p
}

/// The usual Wake-on-LAN ports, broadcast to both.
pub const WOL_PORTS: [u16; 2] = [9, 7];

// ── Base64 ─────────────────────────────────────────────────────────────────────────────────────

const B64: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

pub fn base64_encode(data: &[u8]) -> String {
    let mut out = String::with_capacity(data.len().div_ceil(3) * 4);
    for chunk in data.chunks(3) {
        let b = [chunk[0], *chunk.get(1).unwrap_or(&0), *chunk.get(2).unwrap_or(&0)];
        let v = (b[0] as u32) << 16 | (b[1] as u32) << 8 | b[2] as u32;
        for k in 0..4 {
            if k <= chunk.len() {
                out.push(B64[(v >> (18 - 6 * k) & 63) as usize] as char);
            } else {
                out.push('=');
            }
        }
    }
    out
}

pub fn base64_decode(text: &str) -> Option<Vec<u8>> {
    let text = text.trim().trim_end_matches('=');
    let mut out = Vec::with_capacity(text.len() * 3 / 4);
    let (mut acc, mut bits) = (0u32, 0);
    for c in text.bytes() {
        let v = B64.iter().position(|b| *b == c)? as u32;
        acc = acc << 6 | v;
        bits += 6;
        if bits >= 8 {
            bits -= 8;
            out.push((acc >> bits) as u8);
            acc &= (1 << bits) - 1;
        }
    }
    Some(out)
}
