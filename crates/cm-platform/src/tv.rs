//! Televisions on the home network: waking one, switching it to this PC, and the way back. Everything
//! here blocks, so it runs on worker threads with a [`Limit`].

use std::net::{Ipv4Addr, UdpSocket};
use std::path::Path;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::{Duration, Instant};

use cm_core::tv::{self as rules, ANDROID_TV, SAMSUNG, TurnedOn, TvControl, TvError, TvStage};
use windows::Win32::NetworkManagement::IpHelper::*;
use windows::Win32::NetworkManagement::Ndis::IfOperStatusUp;
use windows::Win32::Networking::WinSock::{AF_INET, SOCKADDR_IN};

pub use crate::tv_samsung::{discover, standby};
use crate::{tv_android, tv_samsung};

/// How long a step may still take, and whether the user called it off.
#[derive(Clone)]
pub struct Limit {
    until: Instant,
    cancelled: Arc<AtomicBool>,
}

impl Limit {
    pub fn new(time: Duration, cancelled: Arc<AtomicBool>) -> Self {
        Self { until: Instant::now() + time, cancelled }
    }

    /// The same step with less time.
    pub(crate) fn within(&self, time: Duration) -> Self {
        Self { until: self.until.min(Instant::now() + time), cancelled: self.cancelled.clone() }
    }

    pub(crate) fn left(&self) -> Result<Duration, TvError> {
        if self.cancelled.load(Ordering::Acquire) {
            return Err(TvError::Cancelled);
        }
        self.until.checked_duration_since(Instant::now()).filter(|d| !d.is_zero()).ok_or(TvError::TimedOut)
    }

    pub(crate) fn cap(&self, time: Duration) -> Result<Duration, TvError> {
        Ok(self.left()?.min(time))
    }

    /// Sleeps in short pieces, so calling the step off takes effect at once.
    pub(crate) fn wait(&self, time: Duration) -> Result<(), TvError> {
        let end = Instant::now() + time;
        while let Some(rest) = end.checked_duration_since(Instant::now()).filter(|d| !d.is_zero()) {
            std::thread::sleep(self.cap(rest)?.min(Duration::from_millis(80)));
        }
        Ok(())
    }
}

/// Which TV to turn on, and the screen it should show.
pub struct Request<'a> {
    pub tv: &'a TvControl,
    /// Stable id of the game screen.
    pub screen: &'a str,
    /// The HDMI input the screen itself reports, read anew at every call.
    pub input: &'a dyn Fn() -> Option<u8>,
    /// Time for someone to press "Allow" on the TV.
    pub approval: Duration,
    pub data: &'a Path,
    pub stage: &'a dyn Fn(TvStage),
}

/// Total time for turning on; Samsung's own confirmation time comes on top.
pub fn time_for(tv: &TvControl, test: bool) -> Duration {
    match tv.samsung_options().confirmation_seconds {
        wait if tv.provider == SAMSUNG && wait > 0 => Duration::from_secs(110 + 2 * u64::from(wait)),
        _ if test || tv.provider == SAMSUNG => rules::TEST_TIMEOUT,
        _ => rules::START_TIMEOUT,
    }
}

pub fn turn_on(request: &Request, limit: &Limit) -> Result<TurnedOn, TvError> {
    match request.tv.provider.as_str() {
        SAMSUNG => tv_samsung::turn_on(request, limit),
        ANDROID_TV => tv_android::turn_on(request, limit).map(|()| TurnedOn::default()),
        _ => Err(TvError::NotConfigured),
    }
}

/// Going back to the PC: an Android TV gets the user's command, standby, or both. A Samsung has its own
/// step, [`standby`], once the desktop is proven to be back.
pub fn go_back(tv: &TvControl, data: &Path, limit: &Limit) -> Result<(), TvError> {
    if tv.has_restore_step() { tv_android::go_back(tv, data, limit) } else { Ok(()) }
}

// ── the local network ──────────────────────────────────────────────────────────────────────────

/// This PC on one of its networks.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(crate) struct Lan {
    pub address: Ipv4Addr,
    pub mask: Ipv4Addr,
}

/// Home networks over cable or Wi-Fi that are up: no VPN, no address reachable from the internet.
pub(crate) fn lans() -> Vec<Lan> {
    let flags = GAA_FLAG_SKIP_ANYCAST | GAA_FLAG_SKIP_MULTICAST | GAA_FLAG_SKIP_DNS_SERVER;
    let mut found = Vec::new();
    let mut size = 32 * 1024;
    // SAFETY: the buffer is aligned for the list and its size is passed along; every pointer in it leads to
    // another place in the same buffer.
    unsafe {
        for _ in 0..3 {
            let mut buffer = vec![0u64; size as usize / 8 + 1];
            let first = buffer.as_mut_ptr().cast::<IP_ADAPTER_ADDRESSES_LH>();
            match GetAdaptersAddresses(AF_INET.0.into(), flags, None, Some(first), &mut size) {
                0 => {
                    let mut adapter = first;
                    while let Some(a) = adapter.as_ref() {
                        adapter = a.Next;
                        if a.OperStatus != IfOperStatusUp || !matches!(a.IfType, IF_TYPE_ETHERNET_CSMACD | IF_TYPE_IEEE80211) {
                            continue;
                        }
                        let mut unicast = a.FirstUnicastAddress;
                        while let Some(u) = unicast.as_ref() {
                            unicast = u.Next;
                            let Some(socket) = u.Address.lpSockaddr.cast::<SOCKADDR_IN>().as_ref().filter(|s| s.sin_family == AF_INET)
                            else {
                                continue;
                            };
                            let address = Ipv4Addr::from(socket.sin_addr.S_un.S_addr.to_ne_bytes());
                            let mask = Ipv4Addr::from(u32::MAX.checked_shl(32 - u32::from(u.OnLinkPrefixLength.min(32))).unwrap_or(0));
                            if address.is_private() {
                                found.push(Lan { address, mask });
                            }
                        }
                    }
                    break;
                }
                111 => {} // ERROR_BUFFER_OVERFLOW: `size` is now what it needs
                _ => break,
            }
        }
    }
    found.truncate(8);
    found
}

/// Sends the packet that wakes a device, a few times and from every network this PC is on.
pub(crate) fn wake(mac: &[u8; 6], limit: &Limit) -> Result<bool, TvError> {
    let packet = rules::wol_packet(mac);
    let mut from: Vec<Ipv4Addr> = lans().iter().map(|l| l.address).collect();
    if from.is_empty() {
        from.push(Ipv4Addr::UNSPECIFIED);
    }
    let sockets: Vec<UdpSocket> =
        from.iter().filter_map(|a| UdpSocket::bind((*a, 0)).ok()).filter(|s| s.set_broadcast(true).is_ok()).collect();
    let mut sent = false;
    for _ in 0..3 {
        for socket in &sockets {
            for port in rules::WOL_PORTS {
                sent |= socket.send_to(&packet, (Ipv4Addr::BROADCAST, port)).is_ok();
            }
        }
        limit.wait(Duration::from_millis(100))?;
    }
    Ok(sent)
}
