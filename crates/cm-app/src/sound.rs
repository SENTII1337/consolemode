//! Interface sounds. They answer the controller only: a mouse and a keyboard already make their own.
//!
//! A thread of its own opens the output when something is played and closes it again a little later,
//! because an open output keeps the sound card awake.

use std::{
    io::Cursor,
    sync::mpsc::{Receiver, RecvTimeoutError, SyncSender, sync_channel},
    time::{Duration, Instant},
};

use rodio::{Decoder, DeviceSinkBuilder, MixerDeviceSink, Player, Source};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Sound {
    Move,
    Tab,
    Confirm,
    Back,
    /// The sound of an opening, by its style.
    Opening(&'static str),
}

enum Order {
    Play(Sound),
    /// The opening was skipped.
    Hush,
}

pub struct Sounds(Option<SyncSender<Order>>);

impl Sounds {
    pub fn start() -> Self {
        let (orders, waiting) = sync_channel(8);
        let thread = std::thread::Builder::new().name("sounds".into()).spawn(move || run(waiting));
        Self(thread.is_ok().then_some(orders))
    }

    /// Without any sound, for the design preview.
    #[cfg(feature = "preview")]
    pub fn silent() -> Self {
        Self(None)
    }

    pub fn play(&self, sound: Sound) {
        self.send(Order::Play(sound));
    }

    pub fn hush(&self) {
        self.send(Order::Hush);
    }

    fn send(&self, order: Order) {
        // With the queue full, one click fewer is better than a late one.
        if let Some(orders) = &self.0 {
            let _ = orders.try_send(order);
        }
    }
}

const LINGER: Duration = Duration::from_secs(20);

fn run(orders: Receiver<Order>) {
    let mut output: Option<(MixerDeviceSink, Instant)> = None;
    let mut opening: Option<Player> = None;
    loop {
        let order = match &output {
            None => orders.recv().map_err(|_| RecvTimeoutError::Disconnected),
            Some((_, until)) => orders.recv_timeout(until.saturating_duration_since(Instant::now())),
        };
        match order {
            Err(RecvTimeoutError::Disconnected) => return,
            Err(RecvTimeoutError::Timeout) => {
                opening = None;
                output = None;
            }
            Ok(Order::Hush) => {
                if let Some(player) = opening.take() {
                    player.stop();
                }
            }
            Ok(Order::Play(sound)) => {
                if output.is_none() {
                    // No output, or one that is busy: stay silent and try again with the next sound.
                    let Ok(mut opened) = DeviceSinkBuilder::open_default_sink() else { continue };
                    opened.log_on_drop(false);
                    output = Some((opened, Instant::now()));
                }
                let Some((mixer, until)) = &mut output else { continue };
                let Ok(source) = Decoder::new(Cursor::new(samples(sound))) else { continue };
                *until = Instant::now() + source.total_duration().unwrap_or(Duration::from_secs(8)) + LINGER;
                if matches!(sound, Sound::Opening(_)) {
                    let player = Player::connect_new(mixer.mixer());
                    player.append(source.amplify(0.8));
                    opening = Some(player);
                } else {
                    mixer.mixer().add(source.amplify(0.6));
                }
            }
        }
    }
}

fn samples(sound: Sound) -> &'static [u8] {
    use cm_core::boot_intro::{PS4, X360};
    match sound {
        Sound::Move => include_bytes!("../assets/sounds/move.wav"),
        Sound::Tab => include_bytes!("../assets/sounds/tab.wav"),
        Sound::Confirm => include_bytes!("../assets/sounds/confirm.wav"),
        Sound::Back => include_bytes!("../assets/sounds/back.wav"),
        Sound::Opening(X360) => include_bytes!("../assets/sounds/bootx360.wav"),
        Sound::Opening(PS4) => include_bytes!("../assets/sounds/bootps4.wav"),
        Sound::Opening(_) => include_bytes!("../assets/sounds/boot.wav"),
    }
}
