//! HTTPS through Windows' own WinHTTP: releases on GitHub, and the TV in the living room. Calls block, so
//! they run on worker threads.

use std::ffi::c_void;
use std::io::Write;
use std::time::Duration;

use windows::Win32::Networking::WinHttp::*;
use windows::Win32::Security::Cryptography::{
    CERT_CONTEXT, CERT_SHA256_HASH_PROP_ID, CertFreeCertificateContext, CertGetCertificateContextProperty,
};
use windows::core::{HSTRING, PCWSTR};

pub const USER_AGENT: &str = concat!("ConsoleMode/", env!("CARGO_PKG_VERSION"));

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum WebError {
    Timeout,
    /// The device showed another certificate than the one it was paired with.
    WrongDevice,
    TooLarge,
    /// The caller stopped it.
    Cancelled,
    Status(u32),
    Failed(String),
}

impl std::fmt::Display for WebError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Timeout => f.write_str("tempo esgotado"),
            Self::WrongDevice => f.write_str("certificado diferente do esperado"),
            Self::TooLarge => f.write_str("resposta grande demais"),
            Self::Cancelled => f.write_str("cancelado"),
            Self::Status(code) => write!(f, "HTTP {code}"),
            Self::Failed(e) => f.write_str(e),
        }
    }
}

impl From<windows::core::Error> for WebError {
    fn from(e: windows::core::Error) -> Self {
        if e.code() == windows::Win32::Foundation::WIN32_ERROR(ERROR_WINHTTP_TIMEOUT).to_hresult() {
            Self::Timeout
        } else {
            Self::Failed(format!("{:08X} {}", e.code().0, e.message().trim()))
        }
    }
}

/// Who may be at the other end.
#[derive(Clone, Copy)]
pub enum Trust<'a> {
    /// Anyone Windows trusts for that name.
    Windows,
    /// A device with a certificate it made itself. This decides from its SHA-256, before anything is sent.
    Device(&'a (dyn Fn(&str) -> bool + Sync)),
    /// A device on the home network that speaks plain HTTP. Nothing secret goes there.
    Local,
}

pub struct Call<'a> {
    pub method: &'a str,
    pub url: &'a str,
    /// Each one ending in `\r\n`.
    pub headers: &'a str,
    pub body: &'a [u8],
    pub trust: Trust<'a>,
    pub redirects: bool,
    /// For connecting, and for each wait for more data.
    pub timeout: Duration,
}

impl<'a> Call<'a> {
    pub fn get(url: &'a str, headers: &'a str) -> Self {
        Self { method: "GET", url, headers, body: &[], trust: Trust::Windows, redirects: true, timeout: Duration::from_secs(15) }
    }
}

struct Handle(*mut c_void);

impl Handle {
    fn new(raw: *mut c_void) -> Result<Self, WebError> {
        if raw.is_null() { Err(windows::core::Error::from_thread().into()) } else { Ok(Self(raw)) }
    }

    fn set(&self, option: u32, value: u32) -> Result<(), WebError> {
        // SAFETY: a live handle and a complete value.
        Ok(unsafe { WinHttpSetOption(Some(self.0), option, Some(&value.to_ne_bytes())) }?)
    }
}

impl Drop for Handle {
    fn drop(&mut self) {
        // SAFETY: owned by this struct.
        unsafe {
            let _ = WinHttpCloseHandle(self.0);
        }
    }
}

/// The check of a device's certificate, handed to WinHTTP's callback.
struct Check<'a> {
    accepts: &'a (dyn Fn(&str) -> bool + Sync),
    refused: std::cell::Cell<bool>,
}

/// Called after the TLS handshake and before the request is written: the last moment at which nothing
/// secret has left this PC. Closing the request here stops it.
unsafe extern "system" fn before_sending(request: *mut c_void, context: usize, status: u32, _: *mut c_void, _: u32) {
    if status != WINHTTP_CALLBACK_STATUS_SENDING_REQUEST || context == 0 {
        return;
    }
    // SAFETY: the context is the `Check` of the call in progress, on this same thread.
    let check = unsafe { &*(context as *const Check) };
    if check.refused.get() {
        return;
    }
    if !fingerprint(request).is_some_and(|f| (check.accepts)(&f)) {
        check.refused.set(true);
        // SAFETY: WinHTTP documents this as the way to call off a request from its callback. `send` then
        // leaves the handle alone.
        unsafe {
            let _ = WinHttpCloseHandle(request);
        }
    }
}

fn fingerprint(request: *mut c_void) -> Option<String> {
    let mut certificate: *mut CERT_CONTEXT = std::ptr::null_mut();
    let mut size = size_of::<*mut CERT_CONTEXT>() as u32;
    let (mut hash, mut length) = ([0u8; 32], 32);
    // SAFETY: a pointer-sized buffer for the pointer; the certificate is freed after its hash is read.
    unsafe {
        WinHttpQueryOption(request, WINHTTP_OPTION_SERVER_CERT_CONTEXT, Some((&raw mut certificate).cast()), &mut size).ok()?;
        if certificate.is_null() {
            return None;
        }
        let read = CertGetCertificateContextProperty(certificate, CERT_SHA256_HASH_PROP_ID, Some(hash.as_mut_ptr().cast()), &mut length);
        let _ = CertFreeCertificateContext(Some(certificate));
        read.ok()?;
    }
    Some(hash.iter().map(|b| format!("{b:02X}")).collect())
}

/// An answer, ready to be read. Closed in this order: request, connection, session.
struct Answer {
    request: Handle,
    _connection: Handle,
    _session: Handle,
    status: u32,
    length: Option<u64>,
}

/// `https://host[:port]/path` in its parts. `local`: `http://` to a private address instead.
fn parts(url: &str, local: bool) -> Option<(&str, u16, &str)> {
    let rest = url.strip_prefix(if local { "http://" } else { "https://" })?;
    let (authority, path) = rest.find('/').map_or((rest, "/"), |i| rest.split_at(i));
    let (host, port) = match authority.rsplit_once(':') {
        Some((host, port)) => (host, port.parse().ok()?),
        None => (authority, if local { 80 } else { 443 }),
    };
    let allowed = if local { cm_core::samsung::local_host(host).is_some() } else { !host.is_empty() && !host.contains(['@', '\\']) };
    allowed.then_some((host, port, path))
}

fn send(call: &Call) -> Result<Answer, WebError> {
    let local = matches!(call.trust, Trust::Local);
    let (host, port, path) = parts(call.url, local).ok_or_else(|| WebError::Failed("endereço não permitido".into()))?;
    let check = match call.trust {
        Trust::Device(accepts) => Some(Check { accepts, refused: Default::default() }),
        Trust::Windows | Trust::Local => None,
    };
    let proxy = if check.is_some() || local { WINHTTP_ACCESS_TYPE_NO_PROXY } else { WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY };
    let time = call.timeout.as_millis() as i32;
    let headers: Vec<u16> = call.headers.encode_utf16().collect();
    // SAFETY: every text and buffer outlives the call it is given to; `check` outlives the request handle.
    unsafe {
        let session = Handle::new(WinHttpOpen(&HSTRING::from(USER_AGENT), proxy, PCWSTR::null(), PCWSTR::null(), 0))?;
        WinHttpSetTimeouts(session.0, time, time, time, time)?;
        let connection = Handle::new(WinHttpConnect(session.0, &HSTRING::from(host), port, 0))?;
        let request = Handle::new(WinHttpOpenRequest(
            connection.0,
            &HSTRING::from(call.method),
            &HSTRING::from(path),
            PCWSTR::null(),
            PCWSTR::null(),
            std::ptr::null(),
            if local { WINHTTP_OPEN_REQUEST_FLAGS(0) } else { WINHTTP_FLAG_SECURE },
        ))?;
        let mut off = WINHTTP_DISABLE_COOKIES;
        if !call.redirects {
            off |= WINHTTP_DISABLE_REDIRECTS;
        }
        if let Some(check) = &check {
            off |= WINHTTP_DISABLE_AUTHENTICATION;
            request.set(
                WINHTTP_OPTION_SECURITY_FLAGS,
                SECURITY_FLAG_IGNORE_UNKNOWN_CA
                    | SECURITY_FLAG_IGNORE_CERT_CN_INVALID
                    | SECURITY_FLAG_IGNORE_CERT_DATE_INVALID
                    | SECURITY_FLAG_IGNORE_CERT_WRONG_USAGE,
            )?;
            WinHttpSetOption(Some(request.0), WINHTTP_OPTION_CONTEXT_VALUE, Some(&(&raw const *check as usize).to_ne_bytes()))?;
            WinHttpSetStatusCallback(request.0, Some(before_sending), WINHTTP_CALLBACK_STATUS_SENDING_REQUEST, 0);
        }
        request.set(WINHTTP_OPTION_DISABLE_FEATURE, off)?;
        let context = check.as_ref().map_or(0, |c| &raw const *c as usize);
        let body = (!call.body.is_empty()).then(|| call.body.as_ptr().cast());
        let size = call.body.len() as u32;
        let sent = WinHttpSendRequest(request.0, (!headers.is_empty()).then_some(&headers[..]), body, size, size, context);
        if check.as_ref().is_some_and(|c| c.refused.get()) {
            // the callback already closed it
            std::mem::forget(request);
            return Err(WebError::WrongDevice);
        }
        // from here on nothing calls back into `check`, which ends with this function
        if check.is_some() {
            WinHttpSetStatusCallback(request.0, None, WINHTTP_CALLBACK_STATUS_SENDING_REQUEST, 0);
        }
        sent?;
        WinHttpReceiveResponse(request.0, std::ptr::null_mut())?;
        let number = |what: u32| {
            let (mut value, mut size) = (0u32, 4u32);
            WinHttpQueryHeaders(
                request.0,
                what | WINHTTP_QUERY_FLAG_NUMBER,
                PCWSTR::null(),
                Some((&raw mut value).cast()),
                &mut size,
                std::ptr::null_mut(),
            )
            .ok()
            .map(|()| value)
        };
        let status = number(WINHTTP_QUERY_STATUS_CODE).unwrap_or(0);
        let length = number(WINHTTP_QUERY_CONTENT_LENGTH).map(u64::from);
        Ok(Answer { request, _connection: connection, _session: session, status, length })
    }
}

impl Answer {
    /// The next piece; 0 is the end.
    fn read(&self, buffer: &mut [u8]) -> Result<usize, WebError> {
        let mut count = 0;
        // SAFETY: the buffer's length is given with it.
        unsafe { WinHttpReadData(self.request.0, buffer.as_mut_ptr().cast(), buffer.len() as u32, &mut count) }?;
        Ok(count as usize)
    }
}

/// Status and body, at most `limit` bytes.
pub fn call(call: &Call, limit: usize) -> Result<(u32, Vec<u8>), WebError> {
    let answer = send(call)?;
    let (mut body, mut buffer) = (Vec::new(), [0u8; 16 * 1024]);
    loop {
        let n = answer.read(&mut buffer)?;
        if n == 0 {
            return Ok((answer.status, body));
        }
        if body.len() + n > limit {
            return Err(WebError::TooLarge);
        }
        body.extend_from_slice(&buffer[..n]);
    }
}

/// A text from GitHub's API. A repository that moved elsewhere is refused, not followed.
pub fn github(url: &str) -> Result<String, WebError> {
    let (status, body) = call(&Call { redirects: false, ..Call::get(url, "Accept: application/vnd.github+json\r\n") }, 4 * 1024 * 1024)?;
    if status != 200 {
        return Err(WebError::Status(status));
    }
    String::from_utf8(body).map_err(|_| WebError::Failed("texto inválido".into()))
}

/// Streams a file. `expected` is its size when known, `limit` the most it may be. `progress` gets the
/// done part, 0 to 1, and stops the download by returning false.
pub fn download(url: &str, to: &mut impl Write, expected: u64, limit: u64, progress: &mut dyn FnMut(f32) -> bool) -> Result<(), WebError> {
    let answer = send(&Call { timeout: Duration::from_secs(30), ..Call::get(url, "Accept: application/octet-stream\r\n") })?;
    if answer.status != 200 {
        return Err(WebError::Status(answer.status));
    }
    let expected = if expected > 0 { expected } else { answer.length.unwrap_or(0) };
    let limit = if expected > 0 { expected.min(limit) } else { limit };
    if answer.length.is_some_and(|l| l > limit) {
        return Err(WebError::TooLarge);
    }
    let (mut done, mut shown, mut buffer) = (0u64, 0, vec![0u8; 80 * 1024]);
    loop {
        let n = answer.read(&mut buffer)?;
        if n == 0 {
            break;
        }
        done += n as u64;
        if done > limit {
            return Err(WebError::TooLarge);
        }
        to.write_all(&buffer[..n]).map_err(|e| WebError::Failed(e.to_string()))?;
        let percent = if expected > 0 { done * 100 / expected } else { 0 };
        if percent > shown || expected == 0 {
            shown = percent;
            if !progress(percent as f32 / 100.) {
                return Err(WebError::Cancelled);
            }
        }
    }
    if done == 0 || (expected > 0 && done != expected) {
        return Err(WebError::Failed("download incompleto".into()));
    }
    to.flush().map_err(|e| WebError::Failed(e.to_string()))
}
