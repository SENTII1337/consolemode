//! Small facts about this Windows: version, language, clock and the user's visual preferences.

use windows::Win32::Foundation::{FILETIME, SYSTEMTIME};
use windows::Win32::Globalization::{DATE_SHORTDATE, GetDateFormatEx, GetTimeFormatEx, GetUserDefaultUILanguage, TIME_NOSECONDS};
use windows::Win32::System::SystemInformation::{GetLocalTime, GetSystemTime};
use windows::Win32::System::Time::{FileTimeToSystemTime, SystemTimeToFileTime, SystemTimeToTzSpecificLocalTime};
use windows::Win32::UI::Accessibility::{HCF_HIGHCONTRASTON, HIGHCONTRASTW};
use windows::Win32::UI::WindowsAndMessaging::{
    SPI_GETCLIENTAREAANIMATION, SPI_GETHIGHCONTRAST, SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS, SystemParametersInfoW,
};
use windows::core::{BOOL, PCWSTR};

use crate::registry;
use crate::text::wide;

/// "Windows 11 Professional 24H2 (build 26100.2605, x86_64)".
pub fn windows_version() -> String {
    const KEY: &str = r"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    let text = |name: &str| registry::machine::<String>(KEY, name).unwrap_or_default().trim().to_string();
    let build: u32 = text("CurrentBuildNumber").parse().unwrap_or(0);
    let revision = registry::machine::<u32>(KEY, "UBR").map(|u| format!(".{u}")).unwrap_or_default();
    let name = [if build >= 22_000 { "Windows 11" } else { "Windows 10" }, &text("EditionID"), &text("DisplayVersion")]
        .iter()
        .filter(|p| !p.is_empty())
        .copied()
        .collect::<Vec<_>>()
        .join(" ");
    format!("{name} (build {build}{revision}, {})", std::env::consts::ARCH)
}

/// Hour and minute on this PC's clock.
pub fn local_time() -> (u16, u16) {
    // SAFETY: no preconditions.
    let now = unsafe { GetLocalTime() };
    (now.wHour, now.wMinute)
}

/// Seconds since the clock's last full minute.
pub fn second() -> u64 {
    // SAFETY: no preconditions.
    unsafe { GetLocalTime() }.wSecond.into()
}

/// The time as this user's Windows writes it, "9:41 PM" or "21:41".
pub fn clock() -> String {
    let mut text = [0u16; 80];
    // SAFETY: the buffer carries its own length; without a time and a language Windows uses its own.
    let length = unsafe { GetTimeFormatEx(PCWSTR::null(), TIME_NOSECONDS, None, PCWSTR::null(), Some(&mut text)) };
    if length > 1 {
        String::from_utf16_lossy(&text[..length as usize - 1])
    } else {
        let (hour, minute) = local_time();
        format!("{hour}:{minute:02}")
    }
}

/// Settings › Accessibility › Visual effects › Animation effects.
pub fn animations_enabled() -> bool {
    let mut on = BOOL(1);
    // SAFETY: this question fills one BOOL.
    let _ =
        unsafe { SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, Some((&raw mut on).cast()), SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0)) };
    on.as_bool()
}

pub fn high_contrast() -> bool {
    let mut state = HIGHCONTRASTW { cbSize: size_of::<HIGHCONTRASTW>() as u32, ..Default::default() };
    // SAFETY: the structure announces its size.
    let read = unsafe {
        SystemParametersInfoW(SPI_GETHIGHCONTRAST, state.cbSize, Some((&raw mut state).cast()), SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0))
    };
    read.is_ok() && state.dwFlags.contains(HCF_HIGHCONTRASTON)
}

/// Windows' display language as a primary language id: 0x16 Portuguese, 0x09 English and so on.
pub fn language() -> u16 {
    // SAFETY: no preconditions.
    unsafe { GetUserDefaultUILanguage() & 0x3FF }
}

/// Local date and time with its distance to UTC, ISO 8601, as the session record keeps it.
pub fn stamp() -> String {
    let ticks = |time: &SYSTEMTIME| {
        let mut file = FILETIME::default();
        // SAFETY: both structs are locals; a date that can't be converted leaves zeros behind.
        let _ = unsafe { SystemTimeToFileTime(time, &mut file) };
        (i64::from(file.dwHighDateTime) << 32) | i64::from(file.dwLowDateTime)
    };
    // SAFETY: no preconditions.
    let (utc, t) = unsafe { (GetSystemTime(), GetLocalTime()) };
    // rounded to minutes, because the clock moved on between the two answers
    let offset = (ticks(&t) - ticks(&utc) + 300_000_000).div_euclid(600_000_000);
    let sign = if offset < 0 { '-' } else { '+' };
    format!(
        "{:04}-{:02}-{:02}T{:02}:{:02}:{:02}.{:03}{sign}{:02}:{:02}",
        t.wYear,
        t.wMonth,
        t.wDay,
        t.wHour,
        t.wMinute,
        t.wSecond,
        t.wMilliseconds,
        offset.abs() / 60,
        offset.abs() % 60
    )
}

/// A moment on this PC's clock, written the way a language writes dates. `utc`: seconds since 1970.
pub fn date(utc: i64, language: &str) -> Option<String> {
    let ticks = u64::try_from(utc.checked_add(11_644_473_600)?.checked_mul(10_000_000)?).ok()?;
    let file = FILETIME { dwLowDateTime: ticks as u32, dwHighDateTime: (ticks >> 32) as u32 };
    let (mut time, mut local) = (SYSTEMTIME::default(), SYSTEMTIME::default());
    // SAFETY: every pointer is to a local.
    unsafe {
        FileTimeToSystemTime(&file, &mut time).ok()?;
        SystemTimeToTzSpecificLocalTime(None, &time, &mut local).ok()?;
    }
    written(&local, language)
}

/// The same for a [`stamp`].
pub fn date_of(stamp: &str, language: &str) -> Option<String> {
    let part = |from: usize, to: usize| stamp.get(from..to)?.parse::<u16>().ok();
    let time = SYSTEMTIME {
        wYear: part(0, 4)?,
        wMonth: part(5, 7)?,
        wDay: part(8, 10)?,
        wHour: part(11, 13)?,
        wMinute: part(14, 16)?,
        ..Default::default()
    };
    written(&time, language)
}

fn written(time: &SYSTEMTIME, language: &str) -> Option<String> {
    let language = wide(language);
    let language = PCWSTR(language.as_ptr());
    let (mut date, mut clock) = ([0u16; 80], [0u16; 80]);
    // SAFETY: the name and the buffers outlive the calls; each result counts its closing zero.
    let (date_length, clock_length) = unsafe {
        (
            GetDateFormatEx(language, DATE_SHORTDATE, Some(time), PCWSTR::null(), Some(&mut date), PCWSTR::null()),
            GetTimeFormatEx(language, TIME_NOSECONDS, Some(time), PCWSTR::null(), Some(&mut clock)),
        )
    };
    let text = |buffer: &[u16], length: i32| (length > 1).then(|| String::from_utf16_lossy(&buffer[..length as usize - 1]));
    Some(format!("{} {}", text(&date, date_length)?, text(&clock, clock_length)?))
}

/// Shows Windows' lock screen, where another account can sign in. Nothing of this session is closed.
pub fn lock_pc() -> bool {
    // SAFETY: no preconditions; the same as Windows + L.
    unsafe { windows::Win32::System::Shutdown::LockWorkStation() }.is_ok()
}

/// Says why the program can't start, when there is no window of its own to say it in.
pub fn complain(text: &str) {
    use windows::Win32::UI::WindowsAndMessaging::{MB_ICONERROR, MB_OK, MessageBoxW};
    let (text, title) = (crate::text::wide(text), crate::text::wide("Console Mode"));
    // SAFETY: two null-terminated texts that outlive the call.
    unsafe { MessageBoxW(None, windows::core::PCWSTR(text.as_ptr()), windows::core::PCWSTR(title.as_ptr()), MB_OK | MB_ICONERROR) };
}
