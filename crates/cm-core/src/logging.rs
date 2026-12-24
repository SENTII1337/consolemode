//! Where the rules write what they did. The platform layer installs the log file as the sink;
//! without one (the design preview) messages go nowhere.

use std::sync::OnceLock;

static SINK: OnceLock<fn(&str)> = OnceLock::new();

/// Installs the sink. Only the first call counts.
pub fn set_sink(sink: fn(&str)) {
    let _ = SINK.set(sink);
}

pub fn write(message: &str) {
    if let Some(sink) = SINK.get() {
        sink(message);
    }
}

/// Writes one formatted line to the diagnostic log.
#[macro_export]
macro_rules! log {
    ($($arg:tt)*) => { $crate::logging::write(&format!($($arg)*)) };
}
