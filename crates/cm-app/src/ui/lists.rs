//! Lists that more than one place opens, so the same choice looks and works the same everywhere.

use cm_core::{
    audio::saved_name,
    display::{Mode, ModeOption, ModeSource, mode_for_size},
    launcher::LauncherId,
    rtss_overlay,
};
use gpui::{Context, SharedString};

use crate::{
    i18n::{language, t, tf},
    model::Model,
    texts,
    ui::{Host, rows::Choices},
};

/// The screens console mode can use.
pub fn screens<V: Host>(model: &Model) -> Choices<V> {
    let chosen = &model.config.focus_monitor;
    let suggested = model.suggestion().filter(|_| chosen.is_empty());
    let about = if model.session.in_session() { t("NextTime") } else { t("ChooseScreenAbout") };
    let mut choices = Choices::new(t("ChooseScreen")).about(about).empty(t("NoScreens"));
    for display in model.all_displays() {
        let screen = &display.screen;
        let id = screen.stable_id();
        let mut about = texts::screen(screen);
        if let Some((best, reason)) = &suggested
            && best.screen.matches(&id)
        {
            choices.start = choices.options.len();
            about = tf("Suggested", &[&about, &texts::suggestion(*reason)]);
        }
        let is_chosen = !chosen.is_empty() && screen.matches(chosen);
        choices = choices.does(model.screen_name(screen), is_chosen, move |model, cx| model.choose_screen(&id, cx)).with(about);
    }
    if !chosen.is_empty() {
        choices = choices.does(t("NoScreen"), false, |model, cx| model.clear_screen(cx)).with(t("NoScreenAbout"));
    }
    choices
}

/// The sizes a picture can have. Another size keeps the refresh rate when the screen offers it.
/// `keep`: what the first entry, no choice at all, means here.
pub fn resolutions<V: Host>(
    options: &[ModeOption],
    now: Option<Mode>,
    keep: Option<SharedString>,
    apply: impl Fn(&mut Model, Option<Mode>, &mut Context<Model>) + Clone + 'static,
) -> Choices<V> {
    let mut choices = Choices::new(t("Resolution")).empty(t("NoModes"));
    if let Some(keep) = keep {
        let apply = apply.clone();
        choices = choices.does(keep, now.is_none_or(|mode| mode.width == 0), move |model, cx| apply(model, None, cx));
    }
    let mut seen = Vec::new();
    for option in options {
        let size = (option.mode.width, option.mode.height);
        if size.0 == 0 || seen.contains(&size) {
            continue;
        }
        seen.push(size);
        let Some(ModeOption { mode, source }) = mode_for_size(options, size, now.as_ref()) else { continue };
        let (apply, chosen) = (apply.clone(), now.is_some_and(|now| (now.width, now.height) == size));
        choices = choices.does(format!("{} × {}", size.0, size.1), chosen, move |model, cx| apply(model, Some(mode), cx));
        if source == ModeSource::Estimated {
            choices = choices.with(t("ModeEstimated"));
        }
    }
    choices
}

/// The refresh rates at the chosen size, or on their own while the size stays as it is.
pub fn rates<V: Host>(
    options: &[ModeOption],
    now: Option<Mode>,
    keep: Option<SharedString>,
    apply: impl Fn(&mut Model, Option<Mode>, &mut Context<Model>) + Clone + 'static,
) -> Choices<V> {
    let size = now.map(|now| (now.width, now.height)).filter(|size| size.0 > 0);
    let mut choices = Choices::new(t("RefreshRate")).empty(t("NoModes"));
    if let Some(keep) = keep.filter(|_| size.is_none()) {
        let apply = apply.clone();
        choices = choices.does(keep, now.is_none(), move |model, cx| apply(model, None, cx));
    }
    let mut modes: Vec<(Mode, bool)> = options
        .iter()
        .map(|option| (option.mode, option.source == ModeSource::Estimated))
        .filter(|(mode, _)| mode.frequency > 0 && size.is_none_or(|size| (mode.width, mode.height) == size))
        .map(|(mode, guess)| (if size.is_some() { mode } else { Mode { width: 0, height: 0, ..mode } }, guess))
        .collect();
    let rate = |mode: &Mode| mode.exact_rate.filter(|rate| rate.is_valid()).map_or(mode.frequency as f64, |rate| rate.hertz());
    modes.sort_by(|(a, a_guess), (b, b_guess)| rate(b).total_cmp(&rate(a)).then(a_guess.cmp(b_guess)));
    modes.dedup_by_key(|(mode, _)| mode.rate_text('.'));
    for (mode, guess) in modes {
        let (apply, text) = (apply.clone(), mode.rate_text(language().decimal));
        let chosen = now.is_some_and(|now| now.rate_text('.') == mode.rate_text('.'));
        choices = choices.does(format!("{text} Hz"), chosen, move |model, cx| apply(model, Some(mode), cx));
        if guess {
            choices = choices.with(t("ModeEstimated"));
        }
    }
    choices
}

/// Where the sound goes in console mode.
pub fn outputs<V: Host>(model: &Model) -> Choices<V> {
    let config = &model.config;
    let (auto, chosen) = (config.audio_auto_switch, config.audio_device_id.as_str());
    let mut choices = Choices::new(t("ChooseSound"))
        .about(t("ChooseSoundAbout"))
        .set(t("SoundAutomatic"), auto, |config| config.audio_auto_switch = true)
        .with(t("SoundAutomaticAbout"))
        .set(t("SoundUnchanged"), !auto && chosen.is_empty(), |config| {
            config.audio_auto_switch = false;
            config.audio_device_id.clear();
            config.audio_device_name.clear();
        })
        .with(t("SoundUnchangedAbout"));
    let outputs = model.sound.as_ref().map(|sound| sound.outputs.as_slice()).unwrap_or_default();
    for output in outputs {
        let (id, name) = (output.id.clone(), output.name.clone());
        choices = choices.set(output.name.clone(), !auto && output.id == chosen, move |config| {
            config.audio_auto_switch = false;
            (config.audio_device_id, config.audio_device_name) = (id.clone(), name.clone());
        });
        choices = choices.with(output_state(output));
    }
    if !chosen.is_empty() && !outputs.iter().any(|output| output.id == chosen) {
        let name = saved_name(outputs, chosen, &config.audio_device_name);
        choices = choices.set(name, !auto, |config| config.audio_auto_switch = false).with(t("SoundNotConnected"));
    }
    choices
}

fn output_state(output: &cm_core::audio::Output) -> SharedString {
    match (output.active, output.is_default) {
        (false, _) => t("SoundNotConnected"),
        (true, true) => t("SoundInUse"),
        (true, false) => "".into(),
    }
}

/// The outputs to switch to right now.
pub fn outputs_now<V: Host>(model: &Model) -> Choices<V> {
    let outputs = model.sound.as_ref().map(|sound| sound.outputs.as_slice()).unwrap_or_default();
    outputs.iter().filter(|output| output.active).fold(
        Choices::new(t("ChooseSound")).about(if model.session.in_session() { t("SoundForNow") } else { "".into() }).empty(t("NoSound")),
        |choices, output| {
            let endpoint = output.endpoint.clone();
            choices.does(output.name.clone(), output.is_default, move |model, cx| model.use_output_now(&endpoint, cx))
        },
    )
}

/// What console mode opens.
pub fn launchers<V: Host>(model: &Model) -> Choices<V> {
    let default = model.config.launcher();
    let found = model.launchers.iter().map(|launcher| launcher.id.clone()).chain([LauncherId::Menu]);
    let mut choices = Choices::new(t("DefaultLauncher"));
    for id in found {
        let (title, about, chosen) = (texts::launcher(&id, &model.config), texts::about_launcher(&id), id == default);
        choices = choices.set(title, chosen, move |config| config.set_launcher(&id)).with(about);
    }
    if default != LauncherId::Menu && model.launcher(&default).is_none() {
        choices = choices.set(texts::launcher(&default, &model.config), true, |_| {}).with(t("LauncherMissing"));
    }
    choices
}

pub fn limit(fps: i32) -> SharedString {
    if fps <= 0 { t("NoLimit") } else { format!("{fps} FPS").into() }
}

/// Frame rate limits: the usual ones, and the one in use when it is another.
pub fn limits<V: Host>(
    now: Option<i32>,
    keep: Option<SharedString>,
    apply: impl Fn(&mut Model, Option<i32>, &mut Context<Model>) + Clone + 'static,
) -> Choices<V> {
    let mut values = vec![0, 30, 48, 50, 59, 60, 72, 75, 90, 120, 144];
    if let Some(now) = now.filter(|now| !values.contains(now)) {
        values.push(now);
        values.sort_unstable();
    }
    let mut choices = Choices::new(t("FrameLimit"));
    if let Some(keep) = keep {
        let apply = apply.clone();
        choices = choices.does(keep, now.is_none(), move |model, cx| apply(model, None, cx));
    }
    for fps in values {
        let apply = apply.clone();
        choices = choices.does(limit(fps), now == Some(fps), move |model, cx| apply(model, Some(fps), cx));
    }
    choices
}

pub fn counter(style: &str) -> SharedString {
    match rtss_overlay::normalize(style) {
        rtss_overlay::OFF => t("CounterOff"),
        rtss_overlay::FPS_ONLY => t("CounterFps"),
        rtss_overlay::COMPACT => t("CounterCompact"),
        rtss_overlay::DETAILED => t("CounterDetailed"),
        rtss_overlay::CUSTOM => t("CounterCustom"),
        _ => t("CounterExternal"),
    }
}

/// What the counter over the game shows.
pub fn counters<V: Host>(now: &str, apply: impl Fn(&mut Model, &'static str, &mut Context<Model>) + Clone + 'static) -> Choices<V> {
    let now = rtss_overlay::normalize(now);
    rtss_overlay::STYLES.into_iter().fold(Choices::new(t("FrameCounter")), |choices, style| {
        let apply = apply.clone();
        let about = match style {
            rtss_overlay::EXTERNAL => t("CounterExternalAbout"),
            rtss_overlay::OFF => t("CounterOffAbout"),
            rtss_overlay::FPS_ONLY => t("CounterFpsAbout"),
            rtss_overlay::COMPACT => t("CounterCompactAbout"),
            rtss_overlay::DETAILED => t("CounterDetailedAbout"),
            _ => t("CounterCustomAbout"),
        };
        choices.does(counter(style), style == now, move |model, cx| apply(model, style, cx)).with(about)
    })
}
