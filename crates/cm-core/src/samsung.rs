//! Samsung Tizen TVs: finding the saved TV again on the local network, its options, reading its
//! answers, and the proof needed before putting it in standby. Network and secrets are
//! `cm_platform::tv`.

use std::collections::BTreeMap;
use std::fmt;
use std::net::Ipv4Addr;

use serde::de::{self, Deserializer, MapAccess, SeqAccess, Visitor};
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};
use sha2::{Digest, Sha256};

use crate::display::{Screen, same};
use crate::tv::{SAMSUNG, TvControl, TvError, parse_mac};

/// Largest answer accepted from a TV.
pub const MAX_RESPONSE: usize = 64 * 1024;
const MAX_DEVICES: usize = 32;

/// Options kept per TV. The defaults are never written.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct SamsungOptions {
    /// Wake-on-LAN packets sent, 1-5.
    pub wake_attempts: u32,
    /// 0: automatic. Otherwise how long to wait for the TV to confirm power and input, 5-60.
    pub confirmation_seconds: u32,
    /// 0: read the input from the screen's EDID.
    pub hdmi_override: u32,
    /// Standby after the session, only when this session turned the TV on.
    pub standby_after_wake: bool,
}

impl Default for SamsungOptions {
    fn default() -> Self {
        Self { wake_attempts: 1, confirmation_seconds: 0, hdmi_override: 0, standby_after_wake: false }
    }
}

impl SamsungOptions {
    fn valid(self) -> Self {
        let keep = |v: u32, range: std::ops::RangeInclusive<u32>, otherwise: u32| if range.contains(&v) { v } else { otherwise };
        Self {
            wake_attempts: keep(self.wake_attempts, 1..=5, 1),
            confirmation_seconds: keep(self.confirmation_seconds, 5..=60, 0),
            hdmi_override: keep(self.hdmi_override, 1..=4, 0),
            ..self
        }
    }
}

type Profiles = BTreeMap<String, SamsungOptions>;

pub fn normalize_profiles(profiles: Profiles) -> Profiles {
    profiles
        .into_iter()
        .filter(|(k, _)| k.len() == 64 && k.bytes().all(|b| b.is_ascii_hexdigit()))
        .map(|(k, v)| (k.to_uppercase(), v.valid()))
        .take(MAX_DEVICES)
        .collect()
}

/// `AA:BB:CC:DD:EE:FF`, or empty when the text isn't the address of one device.
pub fn normalize_mac(text: &str) -> String {
    match parse_mac(text) {
        Some(mac) if mac.iter().any(|b| *b != 0) && mac[0] & 1 == 0 => mac.map(|b| format!("{b:02X}")).join(":"),
        _ => String::new(),
    }
}

fn hash(value: &str) -> String {
    Sha256::digest(value.as_bytes()).iter().map(|b| format!("{b:02X}")).collect()
}

/// Names a TV without keeping its id or address in the settings keys or file names.
fn identity(mac: &str, device_id: &str) -> String {
    match device_id.trim() {
        "" => hash(&format!("mac:{}", normalize_mac(mac))),
        id => hash(&format!("id:{id}")),
    }
}

fn key(mac: &str, device_id: &str) -> Option<String> {
    (!device_id.trim().is_empty() || !normalize_mac(mac).is_empty()).then(|| identity(mac, device_id))
}

impl TvControl {
    pub fn samsung_options(&self) -> SamsungOptions {
        key(&self.mac_address, &self.samsung_device_id)
            .and_then(|k| self.samsung_profiles.get(&k))
            .map_or_else(SamsungOptions::default, |o| o.valid())
    }

    /// Saves the options for the TV in use. Standby needs a TV that identifies itself.
    pub fn set_samsung_options(&mut self, options: SamsungOptions) {
        let mut profiles = normalize_profiles(std::mem::take(&mut self.samsung_profiles));
        if let Some(key) = key(&self.mac_address, &self.samsung_device_id) {
            let options = SamsungOptions {
                standby_after_wake: options.standby_after_wake && !self.samsung_device_id.trim().is_empty(),
                ..options.valid()
            };
            profiles.remove(&key);
            if options != SamsungOptions::default() {
                if profiles.len() == MAX_DEVICES {
                    profiles.pop_first();
                }
                profiles.insert(key, options);
            }
        }
        self.samsung_profiles = profiles;
    }

    /// Takes a discovered TV into the settings. The same TV keeps what the network didn't say this time,
    /// and its options move to its better identity.
    pub fn select_samsung(&mut self, found: &SamsungTv) {
        let same = matches(found, &self.mac_address, &self.samsung_device_id);
        let options = self.samsung_options();
        self.samsung_host = found.host.clone();
        if !same || !found.mac.is_empty() {
            self.mac_address = found.mac.clone();
        }
        if !same || !found.device_id.is_empty() {
            self.samsung_device_id = found.device_id.clone();
        }
        if same {
            self.set_samsung_options(options);
        }
    }

    fn samsung_identity(&self) -> (String, String) {
        (self.samsung_device_id.clone(), self.samsung_host.clone())
    }
}

// ── finding the TV ─────────────────────────────────────────────────────────────────────────────

/// A TV that answered on the local network.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct SamsungTv {
    pub host: String,
    pub name: String,
    pub model: String,
    pub mac: String,
    pub device_id: String,
}

impl SamsungTv {
    /// Reads the TV's own description. `neighbor_mac`: what Windows knows about the address, used when
    /// the TV doesn't say.
    pub fn parse(json: &str, host: Ipv4Addr, neighbor_mac: Option<&str>) -> Option<Self> {
        let root: Value = serde_json::from_str(json).ok()?;
        let device = root.get("device")?.as_object()?;
        if text(root.get("type")) != "Samsung SmartTV" {
            return None;
        }
        let first = |options: [String; 3]| options.into_iter().find(|s| !s.is_empty());
        let model = first([text(device.get("modelName")), text(device.get("model")), String::new()])?;
        let name = first([text(device.get("name")), text(root.get("name")), model.clone()])?;
        let wireless = text(device.get("networkType")).eq_ignore_ascii_case("wireless");
        let wifi = if wireless { normalize_mac(&text(device.get("wifiMac"))) } else { String::new() };
        let mac = if wifi.is_empty() { neighbor_mac.map(normalize_mac).unwrap_or_default() } else { wifi };
        Some(Self { host: host.to_string(), name, model, mac, device_id: device_id(device)? })
    }
}

fn text(value: Option<&Value>) -> String {
    let raw = value.and_then(Value::as_str).unwrap_or_default();
    let decoded = raw.replace("&quot;", "\"").replace("&#39;", "'").replace("&lt;", "<").replace("&gt;", ">").replace("&amp;", "&");
    decoded.chars().filter(|c| !c.is_control()).take(128).collect::<String>().trim().to_string()
}

/// Empty when the TV has no id; None when what it says can't be trusted.
fn device_id(device: &Map<String, Value>) -> Option<String> {
    for key in ["id", "duid", "DUID"] {
        match device.get(key) {
            None | Some(Value::Null) => continue,
            Some(Value::String(id)) if id.len() <= 256 && !id.chars().any(char::is_control) => {
                if !id.trim().is_empty() {
                    return Some(id.trim().to_string());
                }
            }
            Some(_) => return None,
        }
    }
    Some(String::new())
}

/// Same id when both sides have one, else the same network address.
pub fn matches(tv: &SamsungTv, mac: &str, device_id: &str) -> bool {
    let id = device_id.trim();
    if !id.is_empty() && !tv.device_id.is_empty() {
        return id == tv.device_id;
    }
    let mac = normalize_mac(mac);
    !mac.is_empty() && mac == normalize_mac(&tv.mac)
}

/// The one TV that matches. Two answers are no answer.
pub fn find_match<'a>(found: &'a [SamsungTv], mac: &str, device_id: &str) -> Option<&'a SamsungTv> {
    let mut hits = found.iter().filter(|tv| matches(tv, mac, device_id));
    hits.next().filter(|_| hits.next().is_none())
}

/// The TV to take without asking after a search: the saved one, or the only one there is.
pub fn choose_automatic<'a>(found: &'a [SamsungTv], host: &str, mac: &str, device_id: &str) -> Option<&'a SamsungTv> {
    if !device_id.trim().is_empty() {
        return find_match(found, mac, device_id);
    }
    let known = normalize_mac(mac);
    if known.is_empty() && !mac.trim().is_empty() {
        return None;
    }
    let mut hits = found.iter().filter(|tv| match (known.is_empty(), host.trim()) {
        (false, _) => tv.mac == known,
        (true, "") => true,
        (true, host) => tv.host == host,
    });
    hits.next().filter(|_| hits.next().is_none())
}

/// A private IPv4 address written the plain way: nothing outside the home network is ever contacted.
pub fn local_host(host: &str) -> Option<Ipv4Addr> {
    host.trim().parse::<Ipv4Addr>().ok().filter(|ip| ip.is_private() && ip.to_string() == host.trim())
}

/// An address on one of this PC's own networks.
pub fn is_on_link(address: Ipv4Addr, local: Ipv4Addr, mask: Ipv4Addr) -> bool {
    let (ip, own, mask) = (u32::from(address), u32::from(local), u32::from(mask));
    let network = own & mask;
    address.is_private() && address != local && ip & mask == network && ip != network && ip != network | !mask
}

/// The addresses worth asking on one network: at most the 254 around this PC.
pub fn scan_addresses(local: Ipv4Addr, mask: Ipv4Addr) -> impl Iterator<Item = Ipv4Addr> {
    let start = u32::from(local) & 0xFFFF_FF00;
    (1..255).map(move |n| Ipv4Addr::from(start + n)).filter(move |ip| is_on_link(*ip, local, mask))
}

// ── pairing token files ────────────────────────────────────────────────────────────────────────

pub fn token_file(mac: &str, device_id: &str) -> String {
    format!("samsung-device-{}.token", identity(mac, device_id))
}

/// Where the token may be, the current name first: older versions named it by address.
pub fn token_candidates(before: &TvControl, now: &TvControl) -> Vec<String> {
    let by_host = |host: &str| format!("samsung-ip-{}.token", hash(host.trim()));
    let mut names = Vec::new();
    for name in [
        token_file(&now.mac_address, &now.samsung_device_id),
        token_file(&before.mac_address, &before.samsung_device_id),
        token_file(&before.mac_address, ""),
        by_host(&before.samsung_host),
        by_host(&now.samsung_host),
    ] {
        if !names.contains(&name) {
            names.push(name);
        }
    }
    names
}

pub fn valid_token(token: &str) -> bool {
    !token.trim().is_empty() && token.len() <= 4096 && !token.chars().any(char::is_control)
}

// ── IP control (JSON-RPC on port 1516) ─────────────────────────────────────────────────────────

pub const CONTROL_PORT: u16 = 1516;

/// Why a call failed: whether trying again can help, and what the user is told.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct CallError {
    pub error: TvError,
    pub transient: bool,
    /// The TV refused this PC's token.
    pub rejected: bool,
}

impl CallError {
    fn new(error: TvError) -> Self {
        Self { error, transient: false, rejected: false }
    }
    /// No answer, or a broken connection: the TV may still be starting.
    pub fn network(detail: String) -> Self {
        Self { error: TvError::Other(detail), transient: true, rejected: false }
    }
}

impl From<TvError> for CallError {
    fn from(error: TvError) -> Self {
        Self::new(error)
    }
}

pub fn request_body(id: u32, method: &str, token: Option<&str>, parameter: Option<(&str, &str)>) -> String {
    let mut body = serde_json::json!({ "jsonrpc": "2.0", "id": id, "method": method });
    if let Some(token) = token {
        body["params"] = serde_json::json!({ "AccessToken": token });
        if let Some((name, value)) = parameter {
            body["params"][name] = value.into();
        }
    }
    body.to_string()
}

/// JSON in which no field repeats. serde_json on its own silently keeps the last of two.
struct Once(Value);

impl<'de> Deserialize<'de> for Once {
    fn deserialize<D: Deserializer<'de>>(from: D) -> Result<Self, D::Error> {
        struct Reader;
        impl<'de> Visitor<'de> for Reader {
            type Value = Value;
            fn expecting(&self, f: &mut fmt::Formatter) -> fmt::Result {
                f.write_str("JSON without repeated fields")
            }
            fn visit_unit<E>(self) -> Result<Value, E> {
                Ok(Value::Null)
            }
            fn visit_bool<E>(self, v: bool) -> Result<Value, E> {
                Ok(v.into())
            }
            fn visit_i64<E>(self, v: i64) -> Result<Value, E> {
                Ok(v.into())
            }
            fn visit_u64<E>(self, v: u64) -> Result<Value, E> {
                Ok(v.into())
            }
            fn visit_f64<E>(self, v: f64) -> Result<Value, E> {
                Ok(v.into())
            }
            fn visit_str<E>(self, v: &str) -> Result<Value, E> {
                Ok(v.into())
            }
            fn visit_seq<A: SeqAccess<'de>>(self, mut items: A) -> Result<Value, A::Error> {
                let mut list = Vec::new();
                while let Some(Once(v)) = items.next_element()? {
                    list.push(v);
                }
                Ok(Value::Array(list))
            }
            fn visit_map<A: MapAccess<'de>>(self, mut fields: A) -> Result<Value, A::Error> {
                let mut map = Map::new();
                while let Some((name, Once(v))) = fields.next_entry::<String, Once>()? {
                    if map.insert(name, v).is_some() {
                        return Err(de::Error::custom("repeated field"));
                    }
                }
                Ok(Value::Object(map))
            }
        }
        from.deserialize_any(Reader).map(Once)
    }
}

/// Reads one answer strictly: a reply to another request, or one that repeats a field, is no answer.
pub fn parse_reply(status: u32, body: &str, id: u32, method: &str) -> Result<Value, CallError> {
    let failure = || CallError::new(TvError::Other(format!("TV Samsung: resposta inválida ({method}, HTTP {status})")));
    if status == 401 || status == 403 {
        return Err(CallError { rejected: true, ..CallError::new(TvError::SamsungPairRequired) });
    }
    let Once(root) = serde_json::from_str(body).map_err(|_| failure())?;
    let fields = root.as_object().ok_or_else(failure)?;
    let same_id = match fields.get("id") {
        None => true,
        Some(Value::String(s)) => *s == id.to_string(),
        Some(v) => v.as_u64() == Some(id as u64),
    };
    if !same_id {
        return Err(failure());
    }
    let error = fields
        .get("error")
        .filter(|e| e.is_object())
        .or_else(|| (fields.contains_key("error") || fields.contains_key("code")).then_some(&root));
    if let Some(error) = error {
        let code = error.get("code").and_then(Value::as_i64).unwrap_or(0);
        return Err(match code {
            -32010 | -32700 => CallError { rejected: true, ..CallError::new(TvError::SamsungPairRequired) },
            -32601 | -32001 if method == "powerControl" => CallError::new(TvError::SamsungPowerUnconfirmed),
            -32601 | -32001 => CallError::new(TvError::SamsungInputUnsupported),
            // the TV is busy starting
            -32002 | -32003 => CallError { transient: true, ..failure() },
            _ => CallError::new(TvError::Other(format!("TV Samsung: {method} recusado, código {code}"))),
        });
    }
    if !(200..300).contains(&status) {
        return Err(failure());
    }
    fields.get("result").cloned().ok_or_else(failure)
}

pub fn access_token(result: &Value) -> Option<String> {
    result.get("AccessToken")?.as_str().filter(|t| valid_token(t)).map(str::to_string)
}
pub fn is_powered_on(result: &Value) -> bool {
    result.get("power").and_then(Value::as_str) == Some("powerOn")
}
pub fn is_powered_off(result: &Value) -> bool {
    result.get("power").and_then(Value::as_str) == Some("powerOff")
}
pub fn is_source(result: &Value, input: u8) -> bool {
    result.get("inputSource").and_then(Value::as_str).is_some_and(|s| s.eq_ignore_ascii_case(&format!("HDMI{input}")))
}

/// The certificate a TV showed first in this session. Its key is self-signed, so the only check there
/// is: every later call must see the same one.
#[derive(Default)]
pub struct PeerCertificate(std::sync::Mutex<Option<String>>);

impl PeerCertificate {
    pub fn expecting(fingerprint: &str) -> Self {
        Self(std::sync::Mutex::new(Some(fingerprint.into())))
    }
    pub fn accept(&self, fingerprint: &str) -> bool {
        if fingerprint.len() != 64 {
            return false;
        }
        let mut known = self.0.lock().unwrap_or_else(|e| e.into_inner());
        known.get_or_insert_with(|| fingerprint.to_string()) == fingerprint
    }
    pub fn fingerprint(&self) -> Option<String> {
        self.0.lock().unwrap_or_else(|e| e.into_inner()).clone()
    }
}

// ── standby ────────────────────────────────────────────────────────────────────────────────────

/// Evidence that this very session turned the TV on, on this PC's input. Without it the TV stays on:
/// someone may be watching it.
#[derive(Clone, Debug)]
pub struct WakeProof {
    identity: (String, String),
    /// The game screen the TV was chosen for.
    screen: String,
    pub fingerprint: String,
    pub input: u8,
    armed: bool,
    device_path: String,
}

impl WakeProof {
    /// `woken`: the TV said it was off, then accepted the power-on.
    pub fn new(tv: &TvControl, screen: &str, observed_id: &str, fingerprint: Option<String>, input: u8, woken: bool) -> Option<Self> {
        let fingerprint = fingerprint.filter(|f| f.len() == 64 && f.bytes().all(|b| b.is_ascii_hexdigit()))?;
        let known = !observed_id.trim().is_empty()
            && tv.samsung_device_id == observed_id
            && local_host(&tv.samsung_host).is_some()
            && !screen.trim().is_empty();
        (woken && known && tv.provider == SAMSUNG && tv.samsung_options().standby_after_wake && (1..=4).contains(&input)).then(|| Self {
            identity: tv.samsung_identity(),
            screen: screen.into(),
            fingerprint,
            input,
            armed: false,
            device_path: String::new(),
        })
    }

    /// The session is on this TV for sure: its own screen is the main one, on the input that was picked.
    pub fn arm(&mut self, game: &Screen) {
        self.armed = game.is_running()
            && game.primary
            && game.hardware_id.get(..3).is_some_and(|v| v.eq_ignore_ascii_case("SAM"))
            && same(&game.stable_id(), &self.screen)
            && game.hdmi_input.is_none_or(|i| i == self.input);
        self.device_path = if self.armed { game.device_path.clone() } else { String::new() };
    }

    /// Whether the desktop is provably on another screen now.
    pub fn desktop_is_back(&self, screens: &[Screen]) -> bool {
        let mut main = screens.iter().filter(|s| s.is_running() && s.primary);
        let (Some(primary), None) = (main.next(), main.next()) else { return false };
        self.armed
            && !primary.matches(&self.screen)
            && (!primary.monitor_id.is_empty() || !primary.hardware_id.is_empty())
            && (self.device_path.is_empty() || !same(&self.device_path, &primary.device_path))
    }

    /// The settings still name the same TV and still ask for standby.
    pub fn still_valid(&self, tv: &TvControl) -> bool {
        self.armed && tv.provider == SAMSUNG && tv.samsung_options().standby_after_wake && tv.samsung_identity() == self.identity
    }

    pub fn is_same_tv(&self, tv: &SamsungTv) -> bool {
        (&tv.device_id, &tv.host) == (&self.identity.0, &self.identity.1)
    }
}
