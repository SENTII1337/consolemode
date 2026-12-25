//! Samsung TVs (Tizen) through their own IP remote. The TV is recognized again before any token is sent:
//! while it slept, the router may have given its address to another one.

use std::net::{Ipv4Addr, SocketAddr, TcpStream, UdpSocket};
use std::os::windows::io::AsRawSocket;
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use std::sync::atomic::{AtomicU32, AtomicUsize, Ordering};
use std::time::{Duration, Instant};

use cm_core::log;
use cm_core::samsung::{self as rules, CallError, PeerCertificate, SamsungTv, WakeProof};
use cm_core::storage;
use cm_core::tv::{Answer, PAIRING_TIMEOUT, TurnedOn, TvControl, TvError, TvStage, parse_mac};
use serde_json::Value;
use windows::Win32::NetworkManagement::IpHelper::{GetIpNetTable, MIB_IPNETROW_LH, MIB_IPNETTABLE};
use windows::Win32::Networking::WinSock::{IP_MULTICAST_IF, IPPROTO_IP, SOCKET, setsockopt};

use crate::secret;
use crate::tv::{Lan, Limit, Request, lans, wake};
use crate::web::{self, Call, Trust, WebError};

const RETRY: Duration = Duration::from_millis(500);
/// One conversation with a TV at a time.
static GATE: Mutex<()> = Mutex::new(());

pub(crate) fn turn_on(request: &Request, limit: &Limit) -> Result<TurnedOn, TvError> {
    let before = request.tv;
    let mac = parse_mac(&rules::normalize_mac(&before.mac_address)).ok_or(TvError::SamsungMacInvalid)?;
    let options = before.samsung_options();
    let mut sent = false;
    for attempt in 0..options.wake_attempts {
        if attempt > 0 {
            limit.wait(Duration::from_millis(800))?;
        }
        sent |= wake(&mac, limit)?;
    }
    if !sent {
        return Err(TvError::Other("Wake-on-LAN não enviado".into()));
    }
    (request.stage)(TvStage::Waking);
    if before.samsung_host.trim().is_empty() {
        return Ok(TurnedOn { answer: Answer::Silence, ..TurnedOn::default() });
    }

    let _gate = GATE.lock().unwrap_or_else(|e| e.into_inner());
    let found = find_again(before, limit)?.ok_or(TvError::SamsungNotFound)?;
    (request.stage)(TvStage::Found);
    let mut now = before.clone();
    now.select_samsung(&found);
    if now != *before {
        log!("TV Samsung: conexão da TV conhecida atualizada pela descoberta local");
    }
    let host = rules::local_host(&now.samsung_host).ok_or(TvError::SamsungNotFound)?;
    wait_for_remote(host, limit)?;
    (request.stage)(TvStage::Connected);

    let peer = PeerCertificate::default();
    let remote = Remote::new(host, &peer);
    let mut tokens = TokenFile::open(request.data, rules::token_candidates(before, &now))?;
    let (token, moved) = match tokens.load() {
        Some(token) => token,
        None if request.approval < PAIRING_TIMEOUT => return Err(TvError::SamsungPairRequired),
        None => {
            let token = remote.pair(&limit.within(request.approval))?;
            if !tokens.save(&token)? {
                return Err(TvError::SamsungPairRequired);
            }
            (token, false)
        }
    };
    let confirmation = (options.confirmation_seconds > 0).then(|| Duration::from_secs(options.confirmation_seconds.into()));
    let switched = (|| {
        let woken = remote.power_on(&token, &limit.within(confirmation.unwrap_or(Duration::from_secs(20))), limit)?;
        (request.stage)(TvStage::On);
        // some TVs report their input only once the panel is on
        let input = if options.hdmi_override > 0 { options.hdmi_override as u8 } else { detect_input(request.input, limit)? };
        remote.select(&token, input, &limit.within(confirmation.unwrap_or(Duration::from_secs(15))), limit)?;
        Ok((woken, input))
    })();
    let (woken, input) = switched.map_err(|e: CallError| {
        if e.rejected
            && let Err(e) = tokens.reject()
        {
            log!("TV Samsung: autorização recusada, não foi possível marcar a cópia ({})", e.describe());
        }
        e.error
    })?;
    (request.stage)(TvStage::Input);
    if moved {
        match tokens.save(&token) {
            Ok(true) => log!("TV Samsung: autorização confirmada e migrada para a identidade estável"),
            Ok(false) => {}
            Err(e) => log!("TV Samsung: migração pendente ({})", e.describe()),
        }
    }
    let proof = WakeProof::new(&now, request.screen, &found.device_id, peer.fingerprint(), input, woken);
    if options.standby_after_wake && proof.is_none() {
        log!("TV Samsung: ficará ligada, não foi esta sessão que a ligou");
    }
    log!("TV Samsung: entrada HDMI{input} confirmada ({})", if options.hdmi_override > 0 { "manual" } else { "EDID" });
    Ok(TurnedOn { answer: Answer::Input(input), settings: (now != *before).then_some(now), proof })
}

/// Puts the TV this session turned on in standby. False: it stays on, because something no longer
/// matches the proof. Never searches, pairs or accepts another certificate.
pub fn standby(tv: &TvControl, proof: &WakeProof, data: &Path, limit: &Limit) -> Result<bool, TvError> {
    if !proof.still_valid(tv) {
        return Ok(false);
    }
    let _gate = GATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(host) = rules::local_host(&tv.samsung_host) else { return Ok(false) };
    if !describe(host, limit)?.is_some_and(|found| proof.is_same_tv(&found)) {
        return Ok(false);
    }
    let Some((token, false)) = TokenFile::open(data, vec![rules::token_file(&tv.mac_address, &tv.samsung_device_id)])?.load() else {
        return Ok(false);
    };
    let peer = PeerCertificate::expecting(&proof.fingerprint);
    let remote = Remote::new(host, &peer);
    let call = |method, parameter| remote.call(method, Some(&token), parameter, limit).map_err(|e| e.error);
    if !rules::is_powered_on(&call("powerControl", None)?) || !rules::is_source(&call("getTVStates", None)?, proof.input) {
        return Ok(false);
    }
    call("powerControl", Some(("power", "powerOff")))?;
    limit.wait(RETRY)?;
    Ok(rules::is_powered_off(&call("powerControl", None)?))
}

fn detect_input(read: &dyn Fn() -> Option<u8>, limit: &Limit) -> Result<u8, TvError> {
    let limit = limit.within(Duration::from_secs(5));
    loop {
        if let Some(input) = read().filter(|i| (1..=4).contains(i)) {
            return Ok(input);
        }
        match limit.wait(RETRY) {
            Err(TvError::TimedOut) => return Err(TvError::SamsungInputUnknown),
            other => other?,
        }
    }
}

// ── the remote ─────────────────────────────────────────────────────────────────────────────────

struct Remote<'a> {
    url: String,
    peer: &'a PeerCertificate,
    id: AtomicU32,
}

impl<'a> Remote<'a> {
    fn new(host: Ipv4Addr, peer: &'a PeerCertificate) -> Self {
        Self { url: format!("https://{host}:{}/", rules::CONTROL_PORT), peer, id: AtomicU32::new(0) }
    }

    fn call(&self, method: &str, token: Option<&str>, parameter: Option<(&str, &str)>, limit: &Limit) -> Result<Value, CallError> {
        let id = self.id.fetch_add(1, Ordering::Relaxed) + 1;
        let body = rules::request_body(id, method, token, parameter);
        // pairing waits for someone to press "Allow"
        let time = if token.is_some() { limit.cap(Duration::from_secs(5))? } else { limit.left()? };
        let accepts = |fingerprint: &str| self.peer.accept(fingerprint);
        let call = Call {
            method: "POST",
            url: &self.url,
            headers: "Content-Type: application/json; charset=utf-8\r\nAccept: application/json\r\nConnection: close\r\n",
            body: body.as_bytes(),
            trust: Trust::Device(&accepts),
            redirects: false,
            timeout: time,
        };
        let (status, reply) = web::call(&call, rules::MAX_RESPONSE).map_err(|e| match e {
            WebError::WrongDevice | WebError::TooLarge => CallError { transient: false, ..CallError::network(format!("TV Samsung: {e}")) },
            e => CallError::network(format!("TV Samsung: {method}: {e}")),
        })?;
        rules::parse_reply(status, &String::from_utf8_lossy(&reply), id, method)
    }

    fn pair(&self, limit: &Limit) -> Result<String, TvError> {
        let reply = self
            .call("createAccessToken", None, None, limit)
            .map_err(|e| if limit.left().is_err() { TvError::SamsungPairRequired } else { e.error })?;
        rules::access_token(&reply).ok_or(TvError::SamsungPairRequired)
    }

    /// Asks for power once and waits until the TV confirms it. True: it said it was off before, so it was
    /// this session that turned it on.
    fn power_on(&self, token: &str, limit: &Limit, whole: &Limit) -> Result<bool, CallError> {
        let (mut asked, mut woken) = (false, false);
        loop {
            match self.call("powerControl", Some(token), None, limit) {
                Ok(state) if rules::is_powered_on(&state) => return Ok(woken),
                Ok(state) if !asked => {
                    asked = true;
                    match self.call("powerControl", Some(token), Some(("power", "powerOn")), limit) {
                        Ok(reply) => woken = rules::is_powered_off(&state) && rules::is_powered_on(&reply),
                        // a starting TV may drop the connection after it took the command: never repeat it
                        Err(e) if e.transient => {}
                        Err(e) => return Err(e),
                    }
                }
                Ok(_) => {}
                Err(e) if e.transient => {}
                Err(e) => return Err(e),
            }
            pause(limit, whole, TvError::SamsungPowerUnconfirmed)?;
        }
    }

    /// Always sends the command: a TV just woken may report the input while still showing its home screen.
    fn select(&self, token: &str, input: u8, limit: &Limit, whole: &Limit) -> Result<(), CallError> {
        let source = format!("HDMI{input}");
        let mut sent = false;
        loop {
            let result = if sent {
                self.call("getTVStates", Some(token), None, limit)
            } else {
                self.call("inputSourceControl", Some(token), Some(("inputSource", &source)), limit)
            };
            match result {
                Ok(state) if sent && rules::is_source(&state, input) => return Ok(()),
                Ok(_) => sent = true,
                Err(e) if e.transient => {}
                Err(e) => return Err(e),
            }
            pause(limit, whole, TvError::SamsungInputUnconfirmed(input))?;
        }
    }
}

/// A short pause; when this part's own time is over, the answer is `late`.
fn pause(limit: &Limit, whole: &Limit, late: TvError) -> Result<(), CallError> {
    match limit.wait(RETRY) {
        Err(TvError::TimedOut) if whole.left().is_ok() => Err(late.into()),
        other => Ok(other?),
    }
}

fn wait_for_remote(host: Ipv4Addr, limit: &Limit) -> Result<(), TvError> {
    let address = SocketAddr::from((host, rules::CONTROL_PORT));
    let until = Instant::now() + Duration::from_secs(18);
    while TcpStream::connect_timeout(&address, limit.cap(Duration::from_secs(2))?).is_err() {
        if Instant::now() >= until {
            return Err(TvError::SamsungUnavailable);
        }
        limit.wait(Duration::from_secs(1))?;
    }
    Ok(())
}

// ── the pairing token ──────────────────────────────────────────────────────────────────────────

/// The token this TV gave this PC. The first name is the current one; the others come from versions that
/// named the file differently. An empty file means the TV refused what was in it.
struct TokenFile {
    path: PathBuf,
    before: Option<String>,
    older: Vec<String>,
}

impl TokenFile {
    fn open(folder: &Path, names: Vec<String>) -> Result<Self, TvError> {
        let mut files = names.iter().map(|n| Self::text(&folder.join(n)));
        let before = files.next().transpose()?.flatten();
        let older = files.flatten().flatten().collect();
        Ok(Self { path: folder.join(&names[0]), before, older })
    }

    fn text(path: &Path) -> Result<Option<String>, TvError> {
        match storage::read_text(path, storage::STATE_LIMIT) {
            Ok(text) => Ok(Some(text)),
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
            Err(e) => Err(TvError::Other(format!("TV Samsung: autorização ilegível ({e})"))),
        }
    }

    /// The token, and whether it still has to be saved the current way.
    fn load(&self) -> Option<(String, bool)> {
        let open = |stored: &str| {
            let plain = if secret::is_protected(stored) { String::from_utf8(secret::unprotect(stored)?).ok()? } else { stored.to_string() };
            rules::valid_token(&plain).then_some(plain)
        };
        match &self.before {
            Some(stored) => open(stored).map(|token| (token, !secret::is_protected(stored))),
            None => self.older.iter().find_map(|stored| open(stored)).map(|token| (token, true)),
        }
    }

    fn save(&mut self, token: &str) -> Result<bool, TvError> {
        self.replace(secret::protect(token.as_bytes()).map_err(TvError::Other)?)
    }

    fn reject(&mut self) -> Result<bool, TvError> {
        self.replace(String::new())
    }

    /// False: the file changed since it was read, so it is left alone.
    fn replace(&mut self, text: String) -> Result<bool, TvError> {
        if Self::text(&self.path)? != self.before {
            return Ok(false);
        }
        storage::write(&self.path, text.as_bytes(), true).map_err(|e| TvError::Other(e.to_string()))?;
        self.before = Some(text);
        Ok(true)
    }
}

// ── finding TVs ────────────────────────────────────────────────────────────────────────────────

/// The saved TV, wherever it is now.
fn find_again(tv: &TvControl, whole: &Limit) -> Result<Option<SamsungTv>, TvError> {
    let limit = whole.within(Duration::from_secs(22));
    let host = rules::local_host(&tv.samsung_host);
    let is_it = |found: &SamsungTv| rules::matches(found, &tv.mac_address, &tv.samsung_device_id);
    let ask = || -> Result<Option<SamsungTv>, TvError> { host.map_or(Ok(None), |h| describe(h, &limit)) };
    let search = || -> Result<Option<SamsungTv>, TvError> {
        let mut current = ask()?;
        if current.is_none() {
            limit.wait(Duration::from_millis(400))?;
            current = ask()?;
        }
        if let Some(found) = current.filter(is_it) {
            return Ok(Some(found));
        }
        let found = discover(&limit)?;
        if found.iter().any(is_it) {
            return Ok(rules::find_match(&found, &tv.mac_address, &tv.samsung_device_id).cloned());
        }
        Ok(ask()?.filter(is_it))
    };
    match search() {
        Err(TvError::TimedOut) if whole.left().is_ok() => Ok(None),
        other => other,
    }
}

/// Asks one address whether it is a Samsung TV.
fn describe(host: Ipv4Addr, limit: &Limit) -> Result<Option<SamsungTv>, TvError> {
    const PORT: u16 = 8001;
    if TcpStream::connect_timeout(&SocketAddr::from((host, PORT)), limit.cap(Duration::from_millis(500))?).is_err() {
        limit.left()?;
        return Ok(None);
    }
    let url = format!("http://{host}:{PORT}/api/v2/");
    let call = Call { trust: Trust::Local, redirects: false, timeout: limit.cap(Duration::from_secs(2))?, ..Call::get(&url, "") };
    let Ok((200, body)) = web::call(&call, rules::MAX_RESPONSE) else { return Ok(None) };
    Ok(String::from_utf8(body).ok().and_then(|text| SamsungTv::parse(&text, host, neighbor(host).as_deref())))
}

/// Every Samsung TV on this PC's networks. Whatever answered in 18 seconds counts.
pub fn discover(whole: &Limit) -> Result<Vec<SamsungTv>, TvError> {
    const WORKERS: usize = 32;
    let limit = whole.within(Duration::from_secs(18));
    let lans = lans();
    let mut addresses: Vec<Ipv4Addr> = std::thread::scope(|scope| {
        let searches: Vec<_> = lans.iter().map(|lan| scope.spawn(|| announce(*lan, &limit))).collect();
        searches.into_iter().flat_map(|s| s.join().unwrap_or_default()).collect()
    });
    for ip in lans.iter().flat_map(|lan| rules::scan_addresses(lan.address, lan.mask)) {
        if !addresses.contains(&ip) {
            addresses.push(ip);
        }
    }
    let (next, found) = (AtomicUsize::new(0), Mutex::new(Vec::new()));
    std::thread::scope(|scope| {
        for _ in 0..WORKERS.min(addresses.len()) {
            scope.spawn(|| {
                while let Some(address) = addresses.get(next.fetch_add(1, Ordering::Relaxed)) {
                    match describe(*address, &limit) {
                        Ok(Some(tv)) => found.lock().unwrap_or_else(|e| e.into_inner()).push(tv),
                        Ok(None) => {}
                        Err(_) => return,
                    }
                }
            });
        }
    });
    if let Err(TvError::Cancelled) = whole.left() {
        return Err(TvError::Cancelled);
    }
    let mut found = found.into_inner().unwrap_or_else(|e| e.into_inner());
    found.sort_by_cached_key(|tv| (tv.name.to_lowercase(), tv.host.clone()));
    Ok(found)
}

/// Asks a whole network who is there (SSDP): finds TVs outside the 254 neighbouring addresses too.
fn announce(lan: Lan, limit: &Limit) -> Vec<Ipv4Addr> {
    const SEARCH: &[u8] = b"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: ssdp:all\r\n\r\n";
    let limit = limit.within(Duration::from_secs(3));
    let mut found = Vec::new();
    let Ok(socket) = UdpSocket::bind((lan.address, 0)) else { return found };
    // SAFETY: a live socket and a complete IPv4 address.
    unsafe { setsockopt(SOCKET(socket.as_raw_socket() as usize), IPPROTO_IP.0, IP_MULTICAST_IF, Some(&lan.address.octets())) };
    if socket.send_to(SEARCH, (Ipv4Addr::new(239, 255, 255, 250), 1900)).is_err() {
        return found;
    }
    let mut reply = [0u8; 2048];
    while let Ok(turn) = limit.cap(Duration::from_millis(250)) {
        if socket.set_read_timeout(Some(turn)).is_err() || found.len() >= 256 {
            break;
        }
        if let Ok((length, SocketAddr::V4(from))) = socket.recv_from(&mut reply)
            && rules::is_on_link(*from.ip(), lan.address, lan.mask)
            && reply[..length].starts_with(b"HTTP/1.1 200")
            && !found.contains(from.ip())
        {
            found.push(*from.ip());
        }
    }
    found
}

/// The hardware address Windows remembers for a neighbour, when there is exactly one.
fn neighbor(host: Ipv4Addr) -> Option<String> {
    let mut size = 0;
    // SAFETY: the first call asks for the size; the rows lie right after the count, inside the buffer.
    let rows = unsafe {
        GetIpNetTable(None, &mut size, false);
        let mut buffer = vec![0u64; size as usize / 8 + 32];
        size = (buffer.len() * 8) as u32;
        let table = buffer.as_mut_ptr().cast::<MIB_IPNETTABLE>();
        if GetIpNetTable(Some(table), &mut size, false) != 0 {
            return None;
        }
        std::slice::from_raw_parts((&raw const (*table).table).cast::<MIB_IPNETROW_LH>(), (*table).dwNumEntries as usize).to_vec()
    };
    let mut hits = rows
        .iter()
        .filter(|r| {
            // SAFETY: both views of this field are plain numbers. 3 is dynamic, 4 static.
            let kind = unsafe { r.Anonymous.dwType };
            r.dwAddr == u32::from_ne_bytes(host.octets()) && r.dwPhysAddrLen == 6 && matches!(kind, 3 | 4)
        })
        .map(|r| r.bPhysAddr[..6].iter().map(|b| format!("{b:02X}")).collect::<Vec<_>>().join(":"));
    hits.next().filter(|_| hits.next().is_none())
}
