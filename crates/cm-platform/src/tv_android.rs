//! Google TV and Android TV over their network debugging (ADB): nothing to install on either side. The
//! first time, the TV asks whether to allow this PC; its key is kept encrypted for this account.

use std::io::{ErrorKind, Read, Write};
use std::net::{TcpStream, ToSocketAddrs};
use std::path::Path;
use std::sync::Mutex;
use std::time::{Duration, Instant};

use cm_core::log;
use cm_core::storage;
use cm_core::tv::{self as rules, TvControl, TvError, TvStage, adb, base64_decode, base64_encode};
use windows::Win32::Foundation::NTSTATUS;
use windows::Win32::Security::Cryptography::*;

use crate::secret;
use crate::tv::{Limit, Request, wake};

pub(crate) fn turn_on(request: &Request, limit: &Limit) -> Result<(), TvError> {
    let mut tv = connect(request.tv, request.approval, true, request.data, limit, request.stage)?;
    (request.stage)(TvStage::Connected);
    tv.shell(&format!("input keyevent {}", adb::KEY_WAKE_UP), limit)?;
    (request.stage)(TvStage::On);
    limit.wait(rules::AFTER_WAKE)?;
    tv.shell(&request.tv.input_shell(), limit)?;
    (request.stage)(TvStage::Input);
    Ok(())
}

/// No Wake-on-LAN here: a TV that is off stays off.
pub(crate) fn go_back(tv: &TvControl, data: &Path, limit: &Limit) -> Result<(), TvError> {
    let mut connection = connect(tv, rules::RESTORE_APPROVAL, false, data, limit, &|_| {})?;
    for (i, command) in adb::restore_commands(&tv.restore_command, tv.turn_off_on_restore).iter().enumerate() {
        if i > 0 {
            limit.wait(rules::BETWEEN_RESTORE_COMMANDS)?;
        }
        connection.shell(command, limit)?;
    }
    Ok(())
}

/// A TV in deep standby has no network until the packet wakes it, and then needs a while to bring it up.
fn connect(
    tv: &TvControl,
    approval: Duration,
    may_wake: bool,
    data: &Path,
    limit: &Limit,
    stage: &dyn Fn(TvStage),
) -> Result<Adb, TvError> {
    if tv.host.trim().is_empty() {
        return Err(TvError::HostMissing);
    }
    let (host, port) = adb::parse_endpoint(&tv.host);
    let key = Key::load_or_create(data).map_err(TvError::Other)?;
    let attempt = || Adb::connect(&host, port, &key, approval, limit);
    let unreachable = || TvError::Unreachable(tv.host.trim().into());
    match attempt() {
        Err(Fail::Network(_)) => {}
        other => return Ok(other?),
    }
    let mac = rules::parse_mac(&tv.mac_address).filter(|_| may_wake).ok_or_else(unreachable)?;
    log!("TV: sem resposta, enviando Wake-on-LAN");
    wake(&mac, limit)?;
    stage(TvStage::Waking);
    let until = Instant::now() + rules::WAKE_WAIT;
    loop {
        limit.wait(rules::WAKE_RETRY)?;
        match attempt() {
            Err(Fail::Network(_)) if Instant::now() < until => {}
            Err(Fail::Network(_)) => return Err(unreachable()),
            other => return Ok(other?),
        }
    }
}

enum Fail {
    /// Nobody listening, or a TV that hung up: it may still be starting.
    Network(String),
    /// No answer in the time given.
    Slow,
    Tv(TvError),
}

impl From<TvError> for Fail {
    fn from(e: TvError) -> Self {
        Self::Tv(e)
    }
}

impl From<Fail> for TvError {
    fn from(fail: Fail) -> Self {
        match fail {
            Fail::Network(e) => Self::Other(e),
            Fail::Slow => Self::TimedOut,
            Fail::Tv(e) => e,
        }
    }
}

impl From<std::io::Error> for Fail {
    fn from(e: std::io::Error) -> Self {
        if matches!(e.kind(), ErrorKind::TimedOut | ErrorKind::WouldBlock) { Self::Slow } else { Self::Network(e.to_string()) }
    }
}

struct Adb {
    stream: TcpStream,
    next: u32,
}

impl Adb {
    fn connect(host: &str, port: u16, key: &Key, approval: Duration, limit: &Limit) -> Result<Self, Fail> {
        let mut last = "endereço da TV não encontrado".to_string();
        for address in (host, port).to_socket_addrs().map_err(|e| Fail::Network(e.to_string()))? {
            match TcpStream::connect_timeout(&address, limit.cap(rules::CONNECT_TIMEOUT)?) {
                Ok(stream) => {
                    let _ = stream.set_nodelay(true);
                    let mut adb = Self { stream, next: 1 };
                    adb.shake_hands(key, approval, limit)?;
                    return Ok(adb);
                }
                Err(e) => last = e.to_string(),
            }
        }
        Err(Fail::Network(last))
    }

    fn shake_hands(&mut self, key: &Key, approval: Duration, limit: &Limit) -> Result<(), Fail> {
        self.send(adb::CONNECT, adb::VERSION, adb::MAX_PAYLOAD, &adb::connect_banner(), limit)?;
        let (mut signed, mut introduced) = (false, false);
        loop {
            let message = match self.read(if introduced { approval } else { rules::HANDSHAKE_TIMEOUT }, limit) {
                Err(Fail::Slow) => {
                    limit.left()?;
                    return Err(if introduced {
                        TvError::NotAllowed.into()
                    } else {
                        Fail::Network("ADB: a TV não respondeu ao handshake".into())
                    });
                }
                other => other?,
            };
            match message.command {
                adb::CONNECT => return Ok(()),
                adb::START_TLS => return Err(TvError::TlsUnsupported.into()),
                adb::AUTH if message.arg0 == adb::AUTH_TOKEN => match adb::on_auth_token(signed, introduced) {
                    adb::AuthStep::SendSignature => {
                        self.send(adb::AUTH, adb::AUTH_SIGNATURE, 0, &key.sign(&message.data).map_err(TvError::Other)?, limit)?;
                        signed = true;
                    }
                    adb::AuthStep::SendPublicKey => {
                        log!("TV: chave deste PC ainda não autorizada; aguardando \"Permitir\" na TV");
                        let name = std::env::var("COMPUTERNAME").unwrap_or_else(|_| "PC".into());
                        self.send(
                            adb::AUTH,
                            adb::AUTH_RSA_PUBLIC_KEY,
                            0,
                            &adb::encode_public_key(&key.modulus, key.exponent, &format!("ConsoleMode@{name}")).map_err(TvError::Other)?,
                            limit,
                        )?;
                        introduced = true;
                    }
                    adb::AuthStep::NotAllowed => return Err(TvError::NotAllowed.into()),
                },
                _ => {}
            }
        }
    }

    fn shell(&mut self, command: &str, limit: &Limit) -> Result<String, Fail> {
        let (local, mut remote, mut output) = (self.next, 0, adb::ShellOutput::default());
        self.next += 1;
        self.send(adb::OPEN, local, 0, &adb::shell_service(command), limit)?;
        loop {
            let message = self.read(limit.left()?, limit)?;
            if message.arg1 != local {
                continue;
            }
            match message.command {
                adb::OKAY => remote = message.arg0,
                adb::WRITE => {
                    output.append(&message.data).map_err(TvError::Other)?;
                    self.send(adb::OKAY, local, message.arg0, &[], limit)?;
                }
                adb::CLOSE => {
                    if remote != 0 {
                        self.send(adb::CLOSE, local, remote, &[], limit)?;
                    }
                    return Ok(output.text());
                }
                _ => {}
            }
        }
    }

    fn send(&mut self, command: u32, arg0: u32, arg1: u32, data: &[u8], limit: &Limit) -> Result<(), Fail> {
        self.stream.set_write_timeout(Some(limit.cap(rules::HANDSHAKE_TIMEOUT)?))?;
        Ok(self.stream.write_all(&adb::encode(command, arg0, arg1, data))?)
    }

    /// Waits for the next message in short turns, so that calling the step off is noticed.
    fn read(&mut self, wait: Duration, limit: &Limit) -> Result<adb::Message, Fail> {
        let limit = limit.within(wait);
        let mut fill = |buffer: &mut [u8]| -> Result<(), Fail> {
            let mut done = 0;
            while done < buffer.len() {
                let turn = match limit.cap(Duration::from_millis(250)) {
                    Err(TvError::TimedOut) => return Err(Fail::Slow),
                    other => other?,
                };
                self.stream.set_read_timeout(Some(turn))?;
                match self.stream.read(&mut buffer[done..]).map_err(Fail::from) {
                    Ok(0) => return Err(Fail::Network("ADB: a TV fechou a conexão".into())),
                    Ok(n) => done += n,
                    Err(Fail::Slow) => {}
                    Err(e) => return Err(e),
                }
            }
            Ok(())
        };
        let mut header = [0u8; adb::HEADER_SIZE];
        fill(&mut header)?;
        let header = adb::decode_header(&header).map_err(TvError::Other)?;
        let mut data = vec![0u8; header.length];
        fill(&mut data)?;
        adb::validate_payload(header.checksum, &data).map_err(TvError::Other)?;
        Ok(adb::Message { command: header.command, arg0: header.arg0, arg1: header.arg1, data })
    }
}

// ── this PC's key ──────────────────────────────────────────────────────────────────────────────

const KEY_FILE: &str = "adbkey.pem";
const BEGIN: &str = "-----BEGIN PRIVATE KEY-----";
const END: &str = "-----END PRIVATE KEY-----";
/// PrivateKeyInfo's algorithm: rsaEncryption, no parameters.
const RSA_ALGORITHM: [u8; 15] = [0x30, 0x0D, 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01, 0x05, 0x00];
static KEY_GATE: Mutex<()> = Mutex::new(());

/// An RSA-2048 key in Windows' cryptography. The file is a PKCS#8 PEM text, encrypted by `secret`, the
/// same in 1.7: a TV that allowed this PC once doesn't ask again after an update.
struct Key {
    algorithm: BCRYPT_ALG_HANDLE,
    handle: BCRYPT_KEY_HANDLE,
    modulus: Vec<u8>,
    exponent: u32,
}

impl Drop for Key {
    fn drop(&mut self) {
        // SAFETY: both were opened by this struct; the key goes before its provider.
        unsafe {
            let _ = BCryptDestroyKey(self.handle);
            let _ = BCryptCloseAlgorithmProvider(self.algorithm, 0);
        }
    }
}

fn check(status: NTSTATUS, what: &str) -> Result<(), String> {
    if status.is_ok() { Ok(()) } else { Err(format!("chave ADB: {what} falhou ({:08X})", status.0)) }
}

/// One DER value with this tag: its content and what follows it.
fn der(tag: u8, data: &[u8]) -> Option<(&[u8], &[u8])> {
    let (first, rest) = data.strip_prefix(&[tag])?.split_first()?;
    let (length, rest) = match first {
        0..=0x7F => (usize::from(*first), rest),
        0x81 | 0x82 => {
            let (n, rest) = rest.split_at_checked(usize::from(first & 3))?;
            (n.iter().fold(0, |all, b| all << 8 | usize::from(*b)), rest)
        }
        _ => return None,
    };
    rest.split_at_checked(length)
}

fn encode(tag: u8, content: &[u8]) -> Vec<u8> {
    let length = content.len() as u16;
    let mut out = vec![tag];
    match length {
        0..=0x7F => out.push(length as u8),
        0x80..=0xFF => out.extend([0x81, length as u8]),
        _ => {
            out.push(0x82);
            out.extend(length.to_be_bytes());
        }
    }
    out.extend_from_slice(content);
    out
}

/// A positive number: no needless zeros in front, and one where it would read as negative.
fn integer(bytes: &[u8]) -> Vec<u8> {
    let start = bytes.iter().position(|b| *b != 0).unwrap_or(bytes.len().saturating_sub(1));
    let sign = bytes.get(start).is_none_or(|b| b & 0x80 != 0);
    encode(0x02, &[if sign { &[0u8][..] } else { &[] }, &bytes[start..]].concat())
}

impl Key {
    fn load_or_create(folder: &Path) -> Result<Self, String> {
        let _gate = KEY_GATE.lock().unwrap_or_else(|e| e.into_inner());
        let path = folder.join(KEY_FILE);
        match storage::read_text(&path, storage::STATE_LIMIT) {
            Ok(stored) => {
                let text = if secret::is_protected(&stored) {
                    secret::unprotect(&stored).and_then(|b| String::from_utf8(b).ok())
                } else {
                    Some(stored.clone())
                };
                match text.as_deref().and_then(Self::from_pem) {
                    Some(key) => {
                        if !secret::is_protected(&stored) {
                            storage::write(&path, secret::protect(stored.trim().as_bytes())?.as_bytes(), true)
                                .map_err(|e| e.to_string())?;
                        }
                        return Ok(key);
                    }
                    None => log!("TV: chave ADB de outro usuário/PC ou ilegível; criando outra (a TV pedirá permissão de novo)"),
                }
            }
            Err(e) if e.kind() == ErrorKind::NotFound => {}
            // a disk error is no reason to replace a key the TV already allowed
            Err(e) => return Err(format!("chave ADB: {e}")),
        }
        let (key, pem) = Self::generate()?;
        storage::write(&path, secret::protect(pem.as_bytes())?.as_bytes(), true).map_err(|e| format!("chave ADB: {e}"))?;
        log!("TV: chave ADB criada");
        Ok(key)
    }

    fn provider() -> Result<BCRYPT_ALG_HANDLE, String> {
        let mut algorithm = BCRYPT_ALG_HANDLE::default();
        check(
            // SAFETY: a valid out pointer and a constant name.
            unsafe { BCryptOpenAlgorithmProvider(&mut algorithm, BCRYPT_RSA_ALGORITHM, None, BCRYPT_OPEN_ALGORITHM_PROVIDER_FLAGS(0)) },
            "RSA",
        )?;
        Ok(algorithm)
    }

    fn from_pem(pem: &str) -> Option<Self> {
        let body: String = pem.trim().strip_prefix(BEGIN)?.strip_suffix(END)?.split_whitespace().collect();
        let file = base64_decode(&body)?;
        let (info, _) = der(0x30, &file)?;
        let (_, rest) = der(0x02, info)?;
        let (_, rest) = der(0x30, rest)?;
        let (key, _) = der(0x04, rest)?;
        let (mut numbers, _) = der(0x30, key)?;
        let mut next = || {
            let (number, rest) = der(0x02, numbers)?;
            numbers = rest;
            Some(&number[number.iter().position(|b| *b != 0).unwrap_or(number.len())..])
        };
        // version, n, e, d, p, q: Windows works out the rest
        let (_, n, e, _, p, q) = (next()?, next()?, next()?, next()?, next()?, next()?);
        if n.len() != 256 || p.len() != 128 || q.len() != 128 || e.is_empty() || e.len() > 4 {
            return None;
        }
        let mut blob: Vec<u8> =
            [BCRYPT_RSAPRIVATE_MAGIC.0, 2048, e.len() as u32, 256, 128, 128].iter().flat_map(|v| v.to_le_bytes()).collect();
        for number in [e, n, p, q] {
            blob.extend_from_slice(number);
        }
        let mut key = Self {
            algorithm: Self::provider().ok()?,
            handle: BCRYPT_KEY_HANDLE::default(),
            modulus: n.to_vec(),
            exponent: e.iter().fold(0, |all, b| all << 8 | u32::from(*b)),
        };
        // SAFETY: a complete private key blob for an open provider.
        check(unsafe { BCryptImportKeyPair(key.algorithm, None, BCRYPT_RSAPRIVATE_BLOB, &mut key.handle, &blob, 0) }, "importar").ok()?;
        Some(key)
    }

    fn generate() -> Result<(Self, String), String> {
        let mut key = Self { algorithm: Self::provider()?, handle: BCRYPT_KEY_HANDLE::default(), modulus: Vec::new(), exponent: 0 };
        let mut size = 0;
        // SAFETY: the key is finished before it is exported, and the buffer is as long as asked for.
        let blob = unsafe {
            check(BCryptGenerateKeyPair(key.algorithm, &mut key.handle, 2048, 0), "gerar")?;
            check(BCryptFinalizeKeyPair(key.handle, 0), "gerar")?;
            check(BCryptExportKey(key.handle, None, BCRYPT_RSAFULLPRIVATE_BLOB, None, &mut size, 0), "exportar")?;
            let mut blob = vec![0u8; size as usize];
            check(BCryptExportKey(key.handle, None, BCRYPT_RSAFULLPRIVATE_BLOB, Some(&mut blob), &mut size, 0), "exportar")?;
            blob
        };
        let word = |i: usize| u32::from_le_bytes([blob[4 * i], blob[4 * i + 1], blob[4 * i + 2], blob[4 * i + 3]]) as usize;
        let (e, n, p, q) = (word(2), word(3), word(4), word(5));
        // exponent, modulus, both primes, their exponents, the coefficient, the private exponent
        let mut at = 24;
        let parts: Vec<&[u8]> = [e, n, p, q, p, q, p, n]
            .iter()
            .map(|l| {
                at += l;
                blob.get(at - l..at)
            })
            .collect::<Option<_>>()
            .ok_or("chave ADB: formato inesperado")?;
        let numbers: Vec<u8> = [&[0u8][..], parts[1], parts[0], parts[7], parts[2], parts[3], parts[4], parts[5], parts[6]]
            .iter()
            .flat_map(|b| integer(b))
            .collect();
        let file = encode(0x30, &[integer(&[0]), RSA_ALGORITHM.to_vec(), encode(0x04, &encode(0x30, &numbers))].concat());
        let lines: Vec<String> = base64_encode(&file).as_bytes().chunks(64).map(|l| String::from_utf8_lossy(l).into_owned()).collect();
        key.modulus = parts[1].to_vec();
        key.exponent = parts[0].iter().fold(0, |all, b| all << 8 | u32::from(*b));
        Ok((key, format!("{BEGIN}\n{}\n{END}", lines.join("\n"))))
    }

    /// Android treats the 20-byte token as if it were a SHA-1 digest.
    fn sign(&self, token: &[u8]) -> Result<Vec<u8>, String> {
        let padding = BCRYPT_PKCS1_PADDING_INFO { pszAlgId: BCRYPT_SHA1_ALGORITHM };
        let (mut signature, mut size) = (vec![0u8; 256], 0);
        check(
            // SAFETY: a signature of a 2048-bit key is 256 bytes long.
            unsafe {
                BCryptSignHash(self.handle, Some((&raw const padding).cast()), token, Some(&mut signature), &mut size, BCRYPT_PAD_PKCS1)
            },
            "assinar",
        )?;
        signature.truncate(size as usize);
        Ok(signature)
    }
}
