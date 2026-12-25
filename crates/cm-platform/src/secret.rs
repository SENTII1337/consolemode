//! Keys and tokens of paired TVs, encrypted by Windows for this account on this PC. A copied data folder
//! doesn't carry control of the TV with it; there the app simply pairs again.

use cm_core::tv::{base64_decode, base64_encode};
use windows::Win32::Foundation::{HLOCAL, LocalFree};
use windows::Win32::Security::Cryptography::{CRYPT_INTEGER_BLOB, CRYPTPROTECT_UI_FORBIDDEN, CryptProtectData, CryptUnprotectData};
use windows::core::w;

const PREFIX: &str = "dpapi:";

pub fn is_protected(stored: &str) -> bool {
    stored.trim_start().starts_with(PREFIX)
}

fn blob(bytes: &[u8]) -> CRYPT_INTEGER_BLOB {
    CRYPT_INTEGER_BLOB { cbData: bytes.len() as u32, pbData: bytes.as_ptr().cast_mut() }
}

/// Copies what Windows allocated, wipes it and gives it back.
fn take(out: CRYPT_INTEGER_BLOB) -> Vec<u8> {
    // SAFETY: a successful call filled the blob with a block of that length, which is ours to free.
    unsafe {
        let bytes = std::slice::from_raw_parts_mut(out.pbData, out.cbData as usize);
        let copy = bytes.to_vec();
        bytes.fill(0);
        let _ = LocalFree(Some(HLOCAL(out.pbData.cast())));
        copy
    }
}

pub fn protect(secret: &[u8]) -> Result<String, String> {
    let mut out = CRYPT_INTEGER_BLOB::default();
    // SAFETY: Windows only reads the input, which outlives the call.
    unsafe { CryptProtectData(&blob(secret), w!("Console Mode"), None, None, None, CRYPTPROTECT_UI_FORBIDDEN, &mut out) }
        .map_err(|e| format!("DPAPI: {}", e.message()))?;
    Ok(format!("{PREFIX}{}", base64_encode(&take(out))))
}

/// None: written by another account or PC, or damaged.
pub fn unprotect(stored: &str) -> Option<Vec<u8>> {
    let data = base64_decode(stored.trim().strip_prefix(PREFIX)?)?;
    let mut out = CRYPT_INTEGER_BLOB::default();
    // SAFETY: as above.
    unsafe { CryptUnprotectData(&blob(&data), None, None, None, None, CRYPTPROTECT_UI_FORBIDDEN, &mut out) }.ok()?;
    Some(take(out))
}
