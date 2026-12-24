//! Text between Rust and Windows.

/// UTF-16 with its final null.
pub fn wide(text: &str) -> Vec<u16> {
    text.encode_utf16().chain([0]).collect()
}

/// A fixed UTF-16 field up to its first null.
pub fn from_wide(text: &[u16]) -> String {
    String::from_utf16_lossy(&text[..text.iter().position(|c| *c == 0).unwrap_or(text.len())])
}

/// Replaces `%NAME%` with this user's environment variables. Unknown names stay as they are.
pub fn expand(text: &str) -> String {
    if !text.contains('%') {
        return text.to_string();
    }
    let source = wide(text);
    let mut out = vec![0u16; 32_768];
    // SAFETY: a null-terminated source, and the buffer's length is passed with it.
    let written =
        unsafe { windows::Win32::System::Environment::ExpandEnvironmentStringsW(windows::core::PCWSTR(source.as_ptr()), Some(&mut out)) }
            as usize;
    if written == 0 || written > out.len() { text.to_string() } else { from_wide(&out) }
}
