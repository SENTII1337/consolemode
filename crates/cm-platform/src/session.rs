//! Whose Windows session this is, whether it is the one in front of the physical screens, and which
//! account may change them. Several people can be signed in at once; only the one at the PC, with the
//! desktop unlocked, may touch displays, sound or a TV.

use std::sync::OnceLock;
use std::sync::atomic::{AtomicBool, Ordering};

use windows::Win32::Foundation::{CloseHandle, HANDLE, HLOCAL, LocalFree, WAIT_ABANDONED, WAIT_OBJECT_0};
use windows::Win32::Security::Authorization::{
    ConvertSidToStringSidW, ConvertStringSecurityDescriptorToSecurityDescriptorW, SDDL_REVISION_1,
};
use windows::Win32::Security::{
    GetTokenInformation, PSECURITY_DESCRIPTOR, SECURITY_ATTRIBUTES, TOKEN_ELEVATION, TOKEN_ELEVATION_TYPE, TOKEN_QUERY, TOKEN_USER,
    TokenElevation, TokenElevationType, TokenElevationTypeDefault, TokenUser,
};
use windows::Win32::System::RemoteDesktop::{ProcessIdToSessionId, WTSGetActiveConsoleSessionId};
use windows::Win32::System::StationsAndDesktops::{
    CloseDesktop, DESKTOP_CONTROL_FLAGS, DESKTOP_READOBJECTS, GetUserObjectInformationW, OpenInputDesktop, UOI_NAME,
};
use windows::Win32::System::Threading::{
    CreateMutexExW, CreateMutexW, GetCurrentProcess, GetCurrentProcessId, OpenProcessToken, ReleaseMutex, WaitForSingleObject,
};
use windows::core::{PCWSTR, PWSTR};

use crate::text::{from_wide, wide};

/// A kernel handle closed when dropped.
pub struct Owned(pub HANDLE);

// SAFETY: a kernel handle may be used and closed from any thread.
unsafe impl Send for Owned {}
// SAFETY: as above; the calls made with it take it by value.
unsafe impl Sync for Owned {}

impl Drop for Owned {
    fn drop(&mut self) {
        if !self.0.is_invalid() {
            // SAFETY: this struct owns the handle.
            let _ = unsafe { CloseHandle(self.0) };
        }
    }
}

fn token() -> windows::core::Result<Owned> {
    let mut token = HANDLE::default();
    // SAFETY: the pseudo handle is always valid; the token is owned from here on.
    unsafe { OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token) }?;
    Ok(Owned(token))
}

/// Windows session of a process.
pub fn session_of(process: u32) -> Option<u32> {
    let mut id = 0;
    // SAFETY: `id` is a valid out pointer.
    unsafe { ProcessIdToSessionId(process, &mut id) }.is_ok().then_some(id)
}

/// This process's own Windows session.
pub fn session_id() -> u32 {
    static ID: OnceLock<u32> = OnceLock::new();
    // SAFETY: no preconditions.
    *ID.get_or_init(|| session_of(unsafe { GetCurrentProcessId() }).unwrap_or(u32::MAX))
}

/// SID of the signed-in account. Accounts are told apart by it, never by name.
pub fn user_sid() -> Option<&'static str> {
    static SID: OnceLock<Option<String>> = OnceLock::new();
    SID.get_or_init(|| {
        let token = token().ok()?;
        let mut needed = 0;
        // SAFETY: the first call asks for the size; the buffer is aligned for TOKEN_USER and that long. The
        // SID points into it, and the string it converts to is freed after being copied.
        unsafe {
            let _ = GetTokenInformation(token.0, TokenUser, None, 0, &mut needed);
            let mut buffer = vec![0u64; (needed as usize).div_ceil(8).max(1)];
            GetTokenInformation(token.0, TokenUser, Some(buffer.as_mut_ptr().cast()), needed, &mut needed).ok()?;
            let user = &*buffer.as_ptr().cast::<TOKEN_USER>();
            let mut text = PWSTR::null();
            ConvertSidToStringSidW(user.User.Sid, &mut text).ok()?;
            let sid = text.to_string().ok();
            let _ = LocalFree(Some(HLOCAL(text.0.cast())));
            sid.filter(|s| s.starts_with("S-1-"))
        }
    })
    .as_deref()
}

/// Name shown for the current account.
pub fn user_name() -> String {
    std::env::var("USERNAME").unwrap_or_default()
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Account {
    Standard,
    /// Administrator, running without elevation as it should.
    Administrator,
    /// This process is elevated: programs it starts would be too.
    Elevated,
}

pub fn account() -> Account {
    fn read<T: Default>(token: &Owned, class: windows::Win32::Security::TOKEN_INFORMATION_CLASS) -> Option<T> {
        let (mut value, mut size) = (T::default(), 0);
        // SAFETY: `value` is exactly the type this class returns, with its size.
        unsafe { GetTokenInformation(token.0, class, Some((&raw mut value).cast()), size_of::<T>() as u32, &mut size) }.ok().map(|()| value)
    }
    let Ok(token) = token() else { return Account::Standard };
    if read::<TOKEN_ELEVATION>(&token, TokenElevation).is_some_and(|e| e.TokenIsElevated != 0) {
        return Account::Elevated;
    }
    match read::<TOKEN_ELEVATION_TYPE>(&token, TokenElevationType) {
        Some(kind) if kind != TokenElevationTypeDefault => Account::Administrator,
        _ => Account::Standard,
    }
}

// ── who is at the PC ───────────────────────────────────────────────────────────────────────────

/// Set from the lock and unlock notifications, which come before the desktop itself changes.
static LOCKED: AtomicBool = AtomicBool::new(false);

/// Windows is closing this account's session.
static CLOSING: AtomicBool = AtomicBool::new(false);

pub(crate) fn note_closing() {
    CLOSING.store(true, Ordering::Release);
}

pub fn is_closing() -> bool {
    CLOSING.load(Ordering::Acquire)
}

/// Takes a `WM_WTSSESSION_CHANGE` reason for this session.
pub(crate) fn note_session_change(reason: u32) {
    match reason {
        // disconnected from the screens, or locked, or signing out
        2 | 4 | 6 | 7 => LOCKED.store(true, Ordering::Release),
        1 | 3 | 5 | 8 => LOCKED.store(false, Ordering::Release),
        _ => {}
    }
}

/// Whether this account is the one using the PC right now: its session is on the physical screens and
/// its own desktop has the input (not the lock screen, the sign-in screen or an elevation prompt). While
/// Windows is closing it shows a screen of its own, but the PC is still this account's.
pub fn is_interactive() -> bool {
    let closing = is_closing();
    if LOCKED.load(Ordering::Acquire) && !closing {
        return false;
    }
    // SAFETY: no preconditions.
    let console = unsafe { WTSGetActiveConsoleSessionId() };
    console != u32::MAX && console == session_id() && (closing || input_desktop().is_some_and(|name| name.eq_ignore_ascii_case("Default")))
}

fn input_desktop() -> Option<String> {
    // SAFETY: the desktop handle is closed below; the buffer length is passed in bytes.
    unsafe {
        let desktop = OpenInputDesktop(DESKTOP_CONTROL_FLAGS(0), false, DESKTOP_READOBJECTS).ok()?;
        let mut name = [0u16; 128];
        let ok = GetUserObjectInformationW(HANDLE(desktop.0), UOI_NAME, Some(name.as_mut_ptr().cast()), size_of_val(&name) as u32, None);
        let _ = CloseDesktop(desktop);
        ok.is_ok().then(|| from_wide(&name))
    }
}

// ── named objects ──────────────────────────────────────────────────────────────────────────────

/// A security descriptor from its text form, freed when dropped.
pub(crate) struct Descriptor(PSECURITY_DESCRIPTOR);

impl Descriptor {
    pub(crate) fn new(sddl: &str) -> Option<Self> {
        let text = wide(sddl);
        let mut descriptor = PSECURITY_DESCRIPTOR::default();
        // SAFETY: `text` is null-terminated; the result is freed in `drop`.
        unsafe { ConvertStringSecurityDescriptorToSecurityDescriptorW(PCWSTR(text.as_ptr()), SDDL_REVISION_1, &mut descriptor, None) }
            .ok()?;
        Some(Self(descriptor))
    }

    /// Only the current user and Windows itself.
    pub(crate) fn private() -> Option<Self> {
        Self::new(&format!("D:P(A;;GA;;;SY)(A;;GA;;;{})", user_sid()?))
    }

    pub(crate) fn raw(&self) -> PSECURITY_DESCRIPTOR {
        self.0
    }

    pub(crate) fn attributes(&self) -> SECURITY_ATTRIBUTES {
        SECURITY_ATTRIBUTES {
            nLength: size_of::<SECURITY_ATTRIBUTES>() as u32,
            lpSecurityDescriptor: self.0.0,
            bInheritHandle: false.into(),
        }
    }
}

impl Drop for Descriptor {
    fn drop(&mut self) {
        // SAFETY: allocated by the conversion above.
        unsafe {
            let _ = LocalFree(Some(HLOCAL(self.0.0)));
        }
    }
}

/// Suffix for names that belong to one account in one Windows session, the same in 1.7 and 2.0: the
/// two never run side by side for one user, and never reach another user's copy.
pub fn suffix() -> Option<String> {
    Some(format!("{}.{}", user_sid()?, session_id()))
}

/// Held while the app runs. A second start finds it taken and hands its command over instead.
pub struct SingleInstance(#[allow(dead_code)] Owned);

impl SingleInstance {
    /// `Ok(None)`: another copy is already running in this session.
    pub fn acquire(name: &str) -> windows::core::Result<Option<Self>> {
        let name = wide(name);
        // SAFETY: `name` is null-terminated. The last error is read right after the call that sets it.
        unsafe {
            let handle = Owned(CreateMutexW(None, false, PCWSTR(name.as_ptr()))?);
            let taken = windows::Win32::Foundation::GetLastError() == windows::Win32::Foundation::ERROR_ALREADY_EXISTS;
            Ok((!taken).then_some(Self(handle)))
        }
    }
}

/// The one thing all accounts on a PC share: who is changing the screens. It holds no data, any signed-in
/// user can only wait for it and release it, and Windows gives it up when its owner ends or crashes.
///
/// It belongs to the thread that took it, so the session engine takes and drops it on its own thread.
pub struct HardwareLock {
    mutex: Owned,
    _thread: std::marker::PhantomData<*const ()>,
}

/// Another account on this PC is using the screens for its own session.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct InUse;

impl HardwareLock {
    pub fn acquire() -> Result<Self, InUse> {
        const SYNCHRONIZE_AND_RELEASE: u32 = 0x0010_0001;
        let name = wide(r"Global\ConsoleMode.Hardware");
        let descriptor = Descriptor::new("D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;0x00100001;;;IU)").ok_or(InUse)?;
        // SAFETY: the name and the descriptor outlive the call. Opening an existing mutex asks only for the
        // two rights everyone has.
        let mutex = Owned(
            unsafe { CreateMutexExW(Some(&descriptor.attributes()), PCWSTR(name.as_ptr()), 0, SYNCHRONIZE_AND_RELEASE) }.map_err(|e| {
                cm_core::log!("Sessão: bloqueio das telas indisponível ({:08X})", e.code().0);
                InUse
            })?,
        );
        // SAFETY: a live mutex handle. Abandoned means its last owner crashed; the ownership is ours.
        let wait = unsafe { WaitForSingleObject(mutex.0, 0) };
        if wait == WAIT_ABANDONED {
            cm_core::log!("Sessão: a última sessão de outra conta não terminou");
        }
        if wait == WAIT_OBJECT_0 || wait == WAIT_ABANDONED { Ok(Self { mutex, _thread: std::marker::PhantomData }) } else { Err(InUse) }
    }
}

impl Drop for HardwareLock {
    fn drop(&mut self) {
        // SAFETY: owned by this thread, which this type cannot leave.
        let _ = unsafe { ReleaseMutex(self.mutex.0) };
    }
}
