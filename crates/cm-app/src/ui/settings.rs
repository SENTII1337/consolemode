//! The settings, by category. Each category is a function from the model to sections of rows, so the
//! pages and the search show the same things.

use cm_core::{
    boot_intro,
    config::{Appearance, Config, OpenAs},
    controller_wake::WakeKind,
    desktop::{CURTAIN, DISCONNECT, TURN_OFF},
    display::{Mode, ModeOption, Screen, mode_options},
    games::{GameKey, GameProfile, clean_arguments, find_profile, put_profile, remove_profile},
    launcher::LauncherId,
    rtss_overlay::{self, FpsOverlayLayout},
    samsung,
    session::{Command, Phase},
    shortcuts::{self, GUIDE, SLOTS, Slot},
    tv,
};
use cm_platform::{registration::StartsWithWindows, rtss::DOWNLOAD_PAGE, session::Account, system};
use cm_ui::{
    Accent, Base, Icon,
    kit::{Spot, Tone},
    motion,
};
use gpui::{AnimationExt, AnyElement, App, Context, IntoElement, ParentElement, SharedString, Styled, Window, div, rems};

use crate::{
    extras::Updating,
    i18n::{self, language, t, tf},
    model::{Look as Read, Model},
    texts,
    ui::{
        Draw, Host, lists,
        root::{Root, margin},
        rows::{self, choose_key},
        sheets::{Ask, Text},
    },
};

// Named for this window, so that closures know what they act on.
type Banner = rows::Banner<Root>;
type Choices = rows::Choices<Root>;
type Section = rows::Section<Root>;
type Setting = rows::Setting<Root>;

pub struct Category {
    /// Names the category, and its title in the catalog.
    pub key: &'static str,
    pub icon: Icon,
    pub sections: fn(&Model) -> Vec<Section>,
}

/// What a session is made of.
pub static SESSION: &[Category] = &[
    Category { key: "Screens", icon: Icon::TV, sections: screens },
    Category { key: "Sound", icon: Icon::SOUND, sections: sound },
    Category { key: "Launchers", icon: Icon::LAUNCH, sections: launchers },
    Category { key: "Performance", icon: Icon::SPEED, sections: performance },
    Category { key: "Tv", icon: Icon::POWER, sections: television },
];

/// What stays the same between sessions.
pub static SYSTEM: &[Category] = &[
    Category { key: "Games", icon: Icon::LOGIN, sections: games },
    Category { key: "Controllers", icon: Icon::PAD, sections: controllers },
    Category { key: "Appearance", icon: Icon::PALETTE, sections: appearance },
    Category { key: "Startup", icon: Icon::WINDOWS, sections: startup },
    Category { key: "Accounts", icon: Icon::PEOPLE, sections: accounts },
    Category { key: "General", icon: Icon::SETTINGS, sections: general },
    Category { key: "Advanced", icon: Icon::TOOLS, sections: advanced },
];

/// A place for each category, for animations that tell them apart.
fn number(key: &str) -> usize {
    SESSION.iter().chain(SYSTEM).position(|category| category.key == key).unwrap_or(0)
}

// ── the page ───────────────────────────────────────────────────────────────────────────────────

impl Root {
    /// The categories on the left, the open one on the right.
    pub(super) fn settings_page(&self, open: &'static Category, draw: &Draw<Self>) -> AnyElement {
        let ui = &draw.ui;
        let all = if SESSION.iter().any(|category| category.key == open.key) { SESSION } else { SYSTEM };
        let rail = ui.zone("rail", || {
            let search = draw.act(|root, _, cx| root.open_search(cx));
            let search = ui.category(Spot::new("search", t("Search")).act(search), Icon::SEARCH, false, draw.window, draw.cx);
            let entries = all
                .iter()
                .map(|category| {
                    let key = category.key;
                    let act = draw.act(move |root, window, cx| root.enter_category(key, window, cx));
                    let spot = Spot::new(format!("category {key}"), t(key)).act(act).first(key == open.key);
                    ui.category(spot, category.icon, key == open.key, draw.window, draw.cx).into_any_element()
                })
                .collect::<Vec<_>>();
            div().flex_none().w(rems(18.)).pt_2().flex().flex_col().gap_1().child(div().pb_4().child(search)).children(entries)
        });
        let content = || {
            div()
                .px_1()
                .pt_2()
                .pb(rems(3.))
                .max_w(rems(60.))
                .child(div().px_4().pb_6().child(ui.title("category title", 1, t(open.key))))
                .child(draw.sections((open.sections)(draw.model), None))
                .into_any_element()
        };
        let scroll = ui.scroll("category", &self.scroll(open.key), ui.theme.background, content);
        div()
            .flex_1()
            .min_h_0()
            .px(rems(margin(draw.window)))
            .pt_4()
            .flex()
            .gap_8()
            .child(rail)
            .child(div().flex_1().min_w_0().flex().flex_col().child(scroll).with_animation(
                ("category", number(open.key)),
                motion::enter(motion::PAGE),
                |page, t| page.opacity(t),
            ))
            .into_any_element()
    }

    /// Pressing a category goes on to its first setting. With a mouse there is nothing to move.
    fn enter_category(&mut self, key: &'static str, window: &mut Window, cx: &mut Context<Self>) {
        let was_open = self.category().is_some_and(|open| open.key == key);
        self.open_category(key, cx);
        if was_open
            && self.nav().ring()
            && let Some(first) = self.first_setting(cx)
        {
            self.nav().clone().focus(first, window, cx);
        }
    }

    /// The first setting of the open category that can be used.
    pub(super) fn first_setting(&self, cx: &App) -> Option<SharedString> {
        let sections = (self.category()?.sections)(self.model().read(cx));
        sections.iter().flat_map(|section| &section.rows).find(|row| row.can_be_used()).map(|row| row.name.clone())
    }
}

/// A setting the search came across.
pub struct Found {
    pub category: &'static Category,
    pub place: SharedString,
    pub title: SharedString,
    pub name: SharedString,
}

const MOST_FOUND: usize = 14;

/// Settings that have every word of `query` in their names, texts or places.
pub fn find(model: &Model, query: &str) -> Vec<Found> {
    let query = plain(query);
    let words: Vec<&str> = query.split_whitespace().collect();
    if words.is_empty() {
        return Vec::new();
    }
    let mut found = Vec::new();
    for category in SESSION.iter().chain(SYSTEM) {
        let place = t(category.key);
        for section in (category.sections)(model) {
            for row in section.rows {
                let title = plain(&row.title);
                let all = format!("{title} {} {} {}", plain(&row.about), plain(&section.title), plain(&place));
                if !words.iter().all(|word| all.contains(word)) {
                    continue;
                }
                let rank = match () {
                    _ if title.starts_with(words[0]) => 0,
                    _ if words.iter().all(|word| title.contains(word)) => 1,
                    _ => 2,
                };
                let place = if section.title.is_empty() || section.title == place {
                    place.clone()
                } else {
                    format!("{place} · {}", section.title).into()
                };
                found.push((rank, Found { category, place, title: row.title, name: row.name }));
            }
        }
    }
    found.sort_by_key(|(rank, _)| *rank);
    found.into_iter().take(MOST_FOUND).map(|(_, found)| found).collect()
}

/// Small letters without marks: "Dźwięk" and "dzwiek" are the same to someone who types with a pad.
fn plain(text: &str) -> String {
    text.chars()
        .flat_map(char::to_lowercase)
        .map(|letter| match letter {
            'ą' | 'á' | 'à' | 'â' | 'ã' | 'ä' | 'æ' => 'a',
            'ć' | 'ç' => 'c',
            'ę' | 'é' | 'è' | 'ê' | 'ë' => 'e',
            'í' | 'ì' | 'î' | 'ï' => 'i',
            'ł' => 'l',
            'ń' | 'ñ' => 'n',
            'ó' | 'ò' | 'ô' | 'õ' | 'ö' | 'œ' => 'o',
            'ś' | 'ß' => 's',
            'ú' | 'ù' | 'û' | 'ü' => 'u',
            'ź' | 'ż' => 'z',
            'ё' => 'е',
            letter => letter,
        })
        .collect()
}

// ── rows that come up again and again ──────────────────────────────────────────────────────────

/// A row that asks for a text. `shape` adds an explanation, an example or a check.
fn typed(key: &'static str, value: &str, shape: fn(Text) -> Text, save: fn(&mut Config, String)) -> Setting {
    let shown = if value.trim().is_empty() { t("NotSet") } else { value.to_owned().into() };
    let value = value.to_owned();
    Setting::action(key, shown, move |root, _, cx| {
        let text = Text::new(t(key), value.clone(), move |model, text, cx| model.change(cx, |config| save(config, text)));
        root.write(shape(text), cx);
    })
}

fn name_of(keys: &[(&'static str, &'static str)], current: &str) -> SharedString {
    keys.iter().find(|(key, _)| *key == current).or(keys.first()).map(|(_, name)| t(name)).unwrap_or_default()
}

/// A setting kept as a word: shows its name, and opens the list of all of them.
fn keyed(
    key: &'static str,
    current: &str,
    keys: &'static [(&'static str, &'static str)],
    set: fn(&mut Config, String),
    get: fn(&Config) -> &str,
) -> Setting {
    Setting::choice(key, name_of(keys, current), move |model| choose_key(key, get(&model.config), keys, set))
}

// ── screens ────────────────────────────────────────────────────────────────────────────────────

/// Everything a screen's picture could be set to.
pub fn modes_of(model: &Model, screen: &Screen) -> Vec<ModeOption> {
    let known = model.modes.get(&screen.stable_id()).cloned().unwrap_or_default();
    mode_options(screen, &known.offered, &known.remembered, model.config.mode_for(&screen.stable_id()).as_ref())
}

fn size_text(mode: Option<Mode>) -> SharedString {
    match mode.filter(|mode| mode.width > 0) {
        Some(mode) => format!("{} × {}", mode.width, mode.height).into(),
        None => t("PictureUnchanged"),
    }
}

fn rate_text(mode: Option<Mode>) -> SharedString {
    match mode.filter(|mode| mode.frequency > 0) {
        Some(mode) => format!("{} Hz", mode.rate_text(language().decimal)).into(),
        None => t("PictureUnchanged"),
    }
}

const STRATEGIES: &[(&str, &str)] = &[(DISCONNECT, "HideDisconnect"), (CURTAIN, "HideBlack"), (TURN_OFF, "HideTurnOff")];

fn screens(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let all = model.all_displays();
    let game = all.iter().find(|display| display.screen.matches(&config.focus_monitor));
    let mut chosen = Section::new("GameScreen").row(
        Setting::choice(
            "ChooseScreen",
            game.map_or_else(|| t("NotSet"), |display| model.screen_name(&display.screen).into()),
            lists::screens,
        )
        .text(game.map(|display| texts::screen(&display.screen)).unwrap_or_else(|| t("ChooseScreenAbout")))
        .icon(Icon::TV),
    );
    if let Some(display) = game {
        let id = display.screen.stable_id();
        let saved = config.mode_for(&id);
        let keep =
            move |model: &mut Model, mode: Option<Mode>, cx: &mut Context<Model>| model.change(cx, |config| config.set_mode(&id, mode));
        let (sizes, rates) = ((display.screen.clone(), keep.clone()), (display.screen.clone(), keep));
        chosen = chosen
            .row(
                Setting::choice("Resolution", size_text(saved), move |model| {
                    let now = model.config.mode_for(&sizes.0.stable_id());
                    lists::resolutions(&modes_of(model, &sizes.0), now, Some(t("PictureUnchanged")), sizes.1.clone())
                })
                .about(),
            )
            .row(Setting::choice("RefreshRate", rate_text(saved), move |model| {
                let now = model.config.mode_for(&rates.0.stable_id());
                lists::rates(&modes_of(model, &rates.0), now, Some(t("PictureUnchanged")), rates.1.clone())
            }));
        let hdr = Setting::switch("Hdr", config.hdr_enable, |config, on| config.hdr_enable = on).about();
        // A screen that is on and has no HDR will not have it in a session either.
        let without = display.screen.is_running() && display.hdr.is_none();
        chosen = chosen.row(if without && !config.hdr_enable { hdr.text(t("HdrMissing")).enabled(false) } else { hdr });
    }
    chosen = chosen.row(
        Setting::switch("Vrr", config.vrr_enable, |config, on| config.vrr_enable = on)
            .about()
            .enabled(model.has_vrr || config.vrr_enable || !model.knows(Read::Tools)),
    );
    let others: Vec<Setting> = all
        .iter()
        .filter(|display| !display.screen.matches(&config.focus_monitor))
        .map(|display| {
            let id = display.screen.stable_id();
            let hidden = config.hide_monitors.iter().any(|hidden| display.screen.matches(hidden));
            let screen = display.screen.clone();
            Setting::switch("OtherScreen", hidden, move |config, on| {
                config.hide_monitors.retain(|hidden| !screen.matches(hidden));
                if on {
                    config.hide_monitors.push(screen.stable_id());
                }
            })
            .named(format!("screen {id}"), tf("TurnsOff", &[&model.screen_name(&display.screen)]))
            .text(texts::screen(&display.screen))
            .icon(Icon::MONITOR)
        })
        .collect();
    let mut rest = Section::new("OtherScreens").about(if others.is_empty() { t("OtherScreensNone") } else { t("OtherScreensAbout") });
    if !others.is_empty() {
        rest = rest.rows(others).row(
            Setting::choice("HideStrategy", name_of(STRATEGIES, &config.hide_strategy), |model| {
                let now = model.config.hide_strategy.clone();
                STRATEGIES.iter().fold(Choices::new(t("HideStrategy")), |choices, (key, name)| {
                    choices
                        .set(t(name), now == *key, move |config| config.hide_strategy = (*key).to_owned())
                        .with(t(&format!("{name}About")))
                })
            })
            .about(),
        );
    }
    let looking = model.is_looking(Read::Displays);
    let again = if looking {
        Setting::busy("LookForScreens", t("Looking"))
    } else {
        Setting::does("LookForScreens", "", |model, cx| model.look(Read::Displays, cx))
    };
    vec![chosen, rest.row(again.icon(Icon::REFRESH))]
}

// ── sound ──────────────────────────────────────────────────────────────────────────────────────

/// The volume of the output in use, for the settings and the panel.
pub fn volume<V: Host>(model: &Model) -> Option<Vec<rows::Setting<V>>> {
    let volume = model.volume.as_ref()?;
    let percent = volume.percent?;
    let value = if volume.muted { t("Muted") } else { format!("{percent}%").into() };
    Some(vec![
        rows::Setting::slider("Volume", percent as f32 / 100., value, |model, by, cx| model.change_volume(by * 5, None, cx))
            .icon(if volume.muted { Icon::MUTED } else { Icon::SOUND }),
        rows::Setting::switch_with("Mute", volume.muted, |model, on, cx| model.change_volume(0, Some(on), cx)),
    ])
}

fn sound(model: &Model) -> Vec<Section> {
    let session = model.session.in_session();
    let mut now = Section::new("SoundNow");
    if model.sound.as_ref().is_some_and(|sound| !sound.outputs.is_empty()) {
        let current = model
            .sound
            .as_ref()
            .and_then(|sound| sound.default_output())
            .map(|output| output.name.clone().into())
            .unwrap_or_else(|| t("NotSet"));
        now = now.row(
            Setting::choice("SoundOutputNow", current, lists::outputs_now)
                .text(if session { t("SoundForNow") } else { "".into() })
                .icon(Icon::SPEAKER),
        );
    }
    now = now.rows(volume(model).unwrap_or_default());
    vec![
        Section::new("InConsoleMode")
            .row(Setting::choice("ChooseSound", chosen_sound(model), lists::outputs).text(t("ChooseSoundAbout")).icon(Icon::SOUND)),
        now.row(
            Setting::does("LookForSound", if model.is_looking(Read::Sound) { t("Looking") } else { "".into() }, |model, cx| {
                model.look(Read::Sound, cx)
            })
            .icon(Icon::REFRESH),
        ),
    ]
}

/// The output in the settings, whatever the session uses at the moment.
fn chosen_sound(model: &Model) -> SharedString {
    let config = &model.config;
    if config.audio_auto_switch {
        t("SoundAutomatic")
    } else if config.audio_device_id.is_empty() {
        t("SoundUnchanged")
    } else {
        let known = model.sound.as_ref().map(|sound| sound.outputs.as_slice()).unwrap_or_default();
        cm_core::audio::saved_name(known, &config.audio_device_id, &config.audio_device_name).into()
    }
}

// ── launchers ──────────────────────────────────────────────────────────────────────────────────

fn launchers(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let found = model.launchers.iter().map(|launcher| {
        let key = launcher.id.key();
        let options = key.clone();
        Setting::action("Launcher", "", move |root, window, cx| root.launcher_options(&options, window, cx))
            .named(format!("launcher {key}"), launcher.title.clone())
            .text(texts::about_launcher(&launcher.id))
            .icon(super::home::glyph(&launcher.id))
    });
    let mut section = Section::new("FoundLaunchers").rows(found);
    if model.knows(Read::Launchers) && model.launchers.is_empty() {
        section = section.about(t("NoLaunchers"));
    }
    let missing: Vec<Setting> = config
        .custom_apps
        .iter()
        .filter(|app| model.knows(Read::Launchers) && model.launcher(&LauncherId::Custom(app.id.clone())).is_none())
        .map(|app| {
            let id = app.id.clone();
            Setting::action("EditApp", "", move |root, _, cx| root.edit_app(&id, cx))
                .named(format!("launcher away {}", app.id), app.title())
                .icon(Icon::LAUNCH)
                .note(Tone::Caution, t("PathNotFound"))
        })
        .collect();
    vec![
        Section::new("InConsoleMode")
            .row(Setting::choice("DefaultLauncher", model.launcher_title(), lists::launchers).about().icon(Icon::PLAY)),
        section
            .rows(missing)
            .row(Setting::action("AddProgram", "", |root, window, cx| root.add_program(window, cx)).about().icon(Icon::ADD))
            .row(Setting::action("AddShortcut", "", |root, window, cx| root.add_shortcut(window, cx)).about().icon(Icon::ADD))
            .row(
                Setting::does("LookForLaunchers", if model.is_looking(Read::Launchers) { t("Looking") } else { "".into() }, |model, cx| {
                    model.look(Read::Launchers, cx)
                })
                .icon(Icon::REFRESH),
            ),
        Section::new("Steam")
            .row(Setting::switch("SteamPointer", config.steam_launcher_mouse, |config, on| config.steam_launcher_mouse = on).about())
            .row(Setting::switch("CloseSteam", config.close_steam_on_restore, |config, on| config.close_steam_on_restore = on).about()),
        Section::titled("Playnite").row(program_file("PlaynitePath", &config.playnite_path, |config, path| config.playnite_path = path)),
    ]
}

/// A program Windows usually finds by itself, and a way to point at another copy.
fn program_file(key: &'static str, path: &str, set: fn(&mut Config, String)) -> Setting {
    let chosen = !path.is_empty();
    Setting::choice(key, if chosen { t("PathOwn") } else { t("PathAutomatic") }, move |_| {
        Choices::new(t(key))
            .about(t(&format!("{key}About")))
            .set(t("PathAutomatic"), !chosen, move |config| set(config, String::new()))
            .opens(t("PathPick"), chosen, move |root, window, cx| {
                root.pick(t(key), (t("FilesPrograms"), "*.exe"), window, cx, move |root, path, cx| {
                    root.model().clone().update(cx, |model, cx| model.change(cx, |config| set(config, Model::path_text(path))));
                });
            })
    })
    .text(if chosen { path.to_owned().into() } else { t(&format!("{key}About")) })
}

/// Everything about one program the user added.
pub fn app(model: &Model, id: &str) -> Vec<Section> {
    let Some(app) = model.config.custom_app(id) else {
        return vec![Section::new("").about(t("LauncherGone"))];
    };
    macro_rules! part {
        ($key:literal, $field:ident, $shape:expr) => {{
            let (own, value) = (id.to_owned(), app.$field.clone());
            let shown: SharedString = if value.trim().is_empty() { t("NotSet") } else { value.clone().into() };
            Setting::action($key, shown, move |root, _, cx| {
                let own = own.clone();
                let text = Text::new(t($key), value.clone(), move |model, text, cx| {
                    model.change(cx, |config| {
                        if let Some(app) = config.custom_apps.iter_mut().find(|app| app.id == own) {
                            app.$field = text;
                        }
                    });
                });
                let shape: fn(Text) -> Text = $shape;
                root.write(shape(text), cx);
            })
        }};
    }
    let (own, mouse, away) = (id.to_owned(), id.to_owned(), id.to_owned());
    let title = app.title();
    let path = Setting::action("AppPath", t("PathPick"), move |root, window, cx| {
        let own = own.clone();
        root.pick(t("AppPath"), (t("FilesPrograms"), "*.exe"), window, cx, move |root, path, cx| {
            root.model().clone().update(cx, |model, cx| {
                model.change(cx, |config| {
                    if let Some(app) = config.custom_apps.iter_mut().find(|app| app.id == own) {
                        app.path = Model::path_text(path);
                        // The old folder belonged to the old program.
                        app.working_directory.clear();
                    }
                })
            });
        });
    });
    let gone = model.knows(Read::Launchers) && model.launcher(&LauncherId::Custom(id.to_owned())).is_none();
    let path = path.text(app.path.clone());
    let remove = Setting::action("RemoveApp", "", move |root, _, cx| {
        let away = away.clone();
        root.ask(
            Ask::new("RemoveApp", move |root, window, cx| {
                root.close_all(window, cx);
                root.shown = None;
                let away = away.clone();
                root.model().clone().update(cx, |model, cx| model.change(cx, |config| config.remove_custom_app(&away)));
            })
            .on("RemoveApp", &title),
            cx,
        );
    });
    vec![
        Section::titled(app.title())
            .row(part!("AppName", name, |text| text.longest(80)))
            .row(if gone { path.note(Tone::Caution, t("PathNotFound")) } else { path })
            .row(part!("AppArguments", arguments, |text| text.about(t("AppArgumentsAbout")).like("--fullscreen").longest(2000)).about())
            .row(part!("AppFolder", working_directory, |text| text.about(t("AppFolderAbout"))).about()),
        Section::new("Advanced")
            .row(part!("AppProcess", watch_process, |text| text.about(t("AppProcessAbout")).like("Game.exe").longest(120)).about())
            .row(
                Setting::switch("AppPointer", app.launcher_mouse, move |config, on| {
                    if let Some(app) = config.custom_apps.iter_mut().find(|app| app.id == mouse) {
                        app.launcher_mouse = on;
                    }
                })
                .about(),
            )
            .row(remove.icon(Icon::DELETE)),
    ]
}

// ── performance ────────────────────────────────────────────────────────────────────────────────

fn performance(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let has_limiter = model.limiter.is_some();
    let can_limit = model.limiter.as_ref().is_some_and(|limiter| limiter.can_limit);
    let banner = (model.knows(Read::Tools) && !has_limiter).then(|| {
        Banner::new(Tone::Neutral, t("RtssMissing"), t("RtssMissingAbout"))
            .action("RtssInstall", |root, _, cx| {
                root.ask(
                    Ask::new("RtssInstall", |root, _, cx| {
                        root.model().clone().update(cx, |model, cx| model.install_limiter(cx));
                    })
                    .plain(),
                    cx,
                )
            })
            .action("RtssPage", |root, _, cx| root.model().read(cx).open(DOWNLOAD_PAGE))
    });
    let state = match &model.limiter {
        _ if model.extras.installing_limiter => Setting::busy("Rtss", t("Installing")),
        Some(limiter) if limiter.version.is_empty() => Setting::info("Rtss", t("Installed")),
        Some(limiter) => Setting::info("Rtss", limiter.version.clone()),
        None if model.knows(Read::Tools) => Setting::info("Rtss", t("NotInstalled")),
        None => Setting::busy("Rtss", t("Looking")),
    };
    let limit = Setting::choice("FrameLimit", lists::limit(config.fps_limit), |model| {
        lists::limits(Some(model.config.fps_limit), None, |model, fps, cx| model.change(cx, |config| config.fps_limit = fps.unwrap_or(0)))
            .about(t("FrameLimitAbout"))
    });
    let limit = if has_limiter && !can_limit { limit.note(Tone::Caution, t("RtssNoCli")) } else { limit.text(t("FrameLimitAbout")) };
    let style = rtss_overlay::normalize(&config.fps_overlay);
    let plan = match &config.session_power_plan {
        None => t("PowerUnchanged"),
        Some(id) => model
            .power_plans
            .iter()
            .find(|plan| plan.id.eq_ignore_ascii_case(id))
            .map_or_else(|| t("PowerGone"), |plan| plan.name.clone().into()),
    };
    vec![
        Section::new("Frames")
            .banner(banner)
            .row(limit.enabled(can_limit || config.fps_limit > 0).icon(Icon::SPEED))
            .row(
                Setting::choice("FrameCounter", lists::counter(style), |model| {
                    lists::counters(&model.config.fps_overlay, |model, style, cx| {
                        model.change(cx, |config| config.fps_overlay = style.to_owned())
                    })
                })
                .about()
                .enabled(has_limiter),
            )
            .row_if(style != rtss_overlay::EXTERNAL && style != rtss_overlay::OFF, || {
                Setting::page("CounterLook", "", counter_look).about().enabled(has_limiter)
            })
            .row(state)
            .row(program_file("RtssPath", &config.rtss_path, |config, path| config.rtss_path = path)),
        Section::new("Computer")
            .row(
                Setting::choice("PowerPlan", plan, power_plans)
                    .about()
                    .icon(Icon::BOLT)
                    .enabled(!model.power_plans.is_empty() || config.session_power_plan.is_some()),
            )
            .row(Setting::switch("LowResources", config.low_resource_mode, |config, on| config.low_resource_mode = on).about()),
    ]
}

fn power_plans(model: &Model) -> Choices {
    let now = model.config.session_power_plan.clone();
    let choices = Choices::new(t("PowerPlan"))
        .about(t("PowerPlanAbout"))
        .set(t("PowerUnchanged"), now.is_none(), |config| config.session_power_plan = None);
    model.power_plans.iter().fold(choices, |choices, plan| {
        let id = plan.id.clone();
        let chosen = now.as_ref().is_some_and(|now| now.eq_ignore_ascii_case(&id));
        choices.set(plan.name.clone(), chosen, move |config| config.session_power_plan = Some(id.clone()))
    })
}

const COUNTER_COLORS: [&str; 5] = ["ColorWhite", "ColorBlue", "ColorGreen", "ColorYellow", "ColorOrange"];
const COUNTER_SIZES: [&str; 3] = ["SizeSmall", "SizeMedium", "SizeLarge"];
const COUNTER_PLACES: [&str; 5] = ["PlaceRtss", "PlaceTopLeft", "PlaceTopRight", "PlaceBottomLeft", "PlaceBottomRight"];

fn counter_look(model: &Model) -> Vec<Section> {
    let layout = &model.config.fps_overlay_layout;
    let part = |key: &'static str, on: bool, set: fn(&mut FpsOverlayLayout, bool)| {
        Setting::switch(key, on, move |config, on| set(&mut config.fps_overlay_layout, on))
    };
    let word = |key: &'static str,
                keys: &'static [&'static str],
                names: &'static [&'static str],
                now: usize,
                set: fn(&mut FpsOverlayLayout, String)| {
        Setting::choice(key, t(names[now]), move |_| {
            keys.iter().zip(names).enumerate().fold(Choices::new(t(key)), |choices, (index, (value, name))| {
                choices.set(t(name), index == now, move |config| set(&mut config.fps_overlay_layout, (*value).to_owned()))
            })
        })
    };
    let at = |keys: &[&str], value: &str| keys.iter().position(|key| *key == value).unwrap_or(0);
    let mut sections = vec![
        Section::new("CounterLook")
            .row(word(
                "CounterPlace",
                &rtss_overlay::POSITIONS,
                &COUNTER_PLACES,
                at(&rtss_overlay::POSITIONS, rtss_overlay::normalize_position(&layout.position)),
                |layout, value| layout.position = value,
            ))
            .row(word(
                "CounterSize",
                &rtss_overlay::SIZES,
                &COUNTER_SIZES,
                at(&rtss_overlay::SIZES, rtss_overlay::normalize_size(&layout.size)),
                |layout, value| layout.size = value,
            ))
            .row(word(
                "CounterColor",
                &rtss_overlay::COLORS,
                &COUNTER_COLORS,
                at(&rtss_overlay::COLORS, &rtss_overlay::normalize_color(&layout.color)),
                |layout, value| layout.color = value,
            ))
            .row(part("CounterCard", layout.card, |layout, on| layout.card = on).about())
            .row(part("CounterOneLine", layout.single_line, |layout, on| layout.single_line = on)),
    ];
    if rtss_overlay::normalize(&model.config.fps_overlay) == rtss_overlay::CUSTOM {
        sections.push(
            Section::new("CounterGame")
                .row(part("ShowFps", layout.show_fps, |layout, on| layout.show_fps = on))
                .row(part("ShowFrameTime", layout.show_frame_time, |layout, on| layout.show_frame_time = on))
                .row(part("ShowApi", layout.show_api, |layout, on| layout.show_api = on)),
        );
        sections.push(
            Section::new("CounterPc")
                .about(t("CounterPcAbout"))
                .row(part("ShowCpu", layout.show_cpu, |layout, on| layout.show_cpu = on))
                .row(part("ShowCpuClock", layout.show_cpu_clock, |layout, on| layout.show_cpu_clock = on))
                .row(part("ShowGpu", layout.show_gpu, |layout, on| layout.show_gpu = on))
                .row(part("ShowGpuClock", layout.show_gpu_clock, |layout, on| layout.show_gpu_clock = on))
                .row(part("ShowGpuTemp", layout.show_gpu_temp, |layout, on| layout.show_gpu_temp = on))
                .row(part("ShowVram", layout.show_vram, |layout, on| layout.show_vram = on))
                .row(part("ShowRam", layout.show_ram, |layout, on| layout.show_ram = on)),
        );
    }
    sections
}

// ── the TV ─────────────────────────────────────────────────────────────────────────────────────

const PROVIDERS: &[(&str, &str)] = &[(tv::NONE, "TvNone"), (tv::SAMSUNG, "TvSamsung"), (tv::ANDROID_TV, "TvAndroid")];

fn check_mac(text: &str) -> Option<SharedString> {
    (!text.is_empty() && tv::parse_mac(text).is_none()).then(|| t("TvMacWrong"))
}

fn television(model: &Model) -> Vec<Section> {
    let (settings, work) = (&model.config.tv, &model.extras.tv);
    let banner = match &work.outcome {
        Some(Ok(tv::Answer::Heard)) => Some(Banner::new(Tone::Good, t("TvAnswered"), t("TvAnsweredAbout"))),
        Some(Ok(tv::Answer::Input(input))) => Some(Banner::new(Tone::Good, t("TvAnswered"), tf("TvAnsweredInput", &[input]))),
        Some(Ok(tv::Answer::Silence)) => Some(Banner::new(Tone::Caution, t("TvWakeSent"), t("TvWakeSentAbout"))),
        Some(Err(problem)) => Some(Banner::new(Tone::Bad, t("ProblemTv"), texts::tv_problem(problem))),
        None => None,
    };
    let provider = Setting::choice("TvProvider", name_of(PROVIDERS, &settings.provider), |model| {
        let now = model.config.tv.provider.clone();
        PROVIDERS.iter().fold(Choices::new(t("TvProvider")).about(t("TvProviderAbout")), |choices, (key, name)| {
            choices.set(t(name), now == *key, move |config| config.tv.select_provider(key)).with(t(&format!("{name}About")))
        })
    });
    let mut sections = vec![Section::new("TvControl").banner(banner).row(provider.text(t("TvProviderAbout")).icon(Icon::TV))];
    let input = |now: i32, key: &'static str, automatic: bool, set: fn(&mut Config, i32)| {
        let name = move |input: i32| if input == 0 { t("TvInputAutomatic") } else { format!("HDMI {input}").into() };
        Setting::choice(key, name(now), move |_| {
            (if automatic { 0 } else { 1 }..=4).fold(Choices::new(t(key)).about(t(&format!("{key}About"))), |choices, input| {
                choices.set(name(input), now == input, move |config| set(config, input))
            })
        })
        .text(t(&format!("{key}About")))
    };
    if settings.provider == tv::SAMSUNG {
        let options = settings.samsung_options();
        let find = if work.searching {
            Setting::action("TvFind", t("Stop"), |root, _, cx| root.model().clone().update(cx, |model, _| model.stop_tv()))
                .text(t("TvSearching"))
        } else {
            Setting::does("TvFind", "", |model, cx| model.find_tvs(cx)).about()
        };
        let found = work.found.iter().flatten().map(|tv| {
            let chosen = samsung::matches(tv, &settings.mac_address, &settings.samsung_device_id);
            let name = if tv.name.trim().is_empty() { tv.model.clone() } else { tv.name.clone() };
            let (pick, text) = (tv.clone(), format!("{}, {}", tv.model, tv.host));
            Setting::does("TvFound", if chosen { t("TvChosen") } else { t("TvChoose") }, move |model, cx| {
                let pick = pick.clone();
                model.change(cx, move |config| config.tv.select_samsung(&pick));
            })
            .named(format!("tv {} {}", tv.mac, tv.host), name)
            .text(text)
            .icon(Icon::TV)
        });
        let nothing = work.found.as_ref().is_some_and(Vec::is_empty);
        let mut search = Section::new("TvSamsung").row(find.icon(Icon::SEARCH)).rows(found);
        if nothing {
            search.rows.push(Setting::info("TvNothing", "").about());
        }
        sections.push(
            search
                .row(
                    typed(
                        "TvMac",
                        &settings.mac_address,
                        |text| text.about(t("TvMacAbout")).like("00:11:22:33:44:55").longest(17).check(check_mac),
                        |config, text| config.tv.mac_address = samsung::normalize_mac(&text),
                    )
                    .about(),
                )
                .row(
                    typed(
                        "TvHost",
                        &settings.samsung_host,
                        |text| {
                            text.about(t("TvHostAbout"))
                                .like("192.168.1.20")
                                .longest(15)
                                .check(|text| (!text.is_empty() && samsung::local_host(text).is_none()).then(|| t("TvHostWrong")))
                        },
                        |config, text| config.tv.samsung_host = text,
                    )
                    .about(),
                )
                .row(input(options.hdmi_override as i32, "TvInputSamsung", true, |config, input| {
                    let options = config.tv.samsung_options();
                    config.tv.set_samsung_options(samsung::SamsungOptions { hdmi_override: input as u32, ..options });
                })),
        );
        let counted = |key: &'static str,
                       now: u32,
                       values: &'static [u32],
                       name: fn(u32) -> SharedString,
                       set: fn(&mut samsung::SamsungOptions, u32)| {
            Setting::choice(key, name(now), move |_| {
                values.iter().fold(Choices::new(t(key)), |choices, value| {
                    choices.set(name(*value), now == *value, move |config| {
                        let mut options = config.tv.samsung_options();
                        set(&mut options, *value);
                        config.tv.set_samsung_options(options);
                    })
                })
            })
        };
        sections.push(
            Section::new("Advanced")
                .row(counted(
                    "TvAttempts",
                    options.wake_attempts,
                    &[1, 2, 3, 4, 5],
                    |value| value.to_string().into(),
                    |options, value| options.wake_attempts = value,
                ))
                .row(counted(
                    "TvWait",
                    options.confirmation_seconds,
                    &[0, 5, 10, 15, 20, 30, 45, 60],
                    |value| if value == 0 { t("Automatic") } else { tf("Seconds", &[&value]) },
                    |options, value| options.confirmation_seconds = value,
                ))
                .row(
                    Setting::switch("TvStandby", options.standby_after_wake, |config, on| {
                        let options = config.tv.samsung_options();
                        config.tv.set_samsung_options(samsung::SamsungOptions { standby_after_wake: on, ..options });
                    })
                    .about()
                    .enabled(!settings.samsung_device_id.trim().is_empty()),
                ),
        );
    } else if settings.provider == tv::ANDROID_TV {
        sections.push(
            Section::new("TvAndroid")
                .about(t("TvAndroidHelp"))
                .row(
                    typed(
                        "TvHost",
                        &settings.host,
                        |text| text.about(t("TvHostAbout")).like("192.168.1.20").longest(120),
                        |config, text| config.tv.host = text,
                    )
                    .about(),
                )
                .row(
                    typed(
                        "TvMacOptional",
                        &settings.mac_address,
                        |text| text.about(t("TvMacOptionalAbout")).like("00:11:22:33:44:55").longest(17).check(check_mac),
                        |config, text| config.tv.mac_address = text,
                    )
                    .about(),
                )
                .row(input(settings.hdmi_input.clamp(1, 4), "TvInput", false, |config, input| config.tv.hdmi_input = input))
                .row(Setting::switch("TvTurnOff", settings.turn_off_on_restore, |config, on| config.tv.turn_off_on_restore = on).about()),
        );
        sections.push(
            Section::new("Advanced")
                .row(
                    typed(
                        "TvInputCommand",
                        &settings.input_command,
                        |text| text.about(t("TvInputCommandAbout")).longest(500),
                        |config, text| config.tv.input_command = text,
                    )
                    .about(),
                )
                .row(
                    typed(
                        "TvRestoreCommand",
                        &settings.restore_command,
                        |text| text.about(t("TvRestoreCommandAbout")).longest(500),
                        |config, text| config.tv.restore_command = text,
                    )
                    .about(),
                ),
        );
    }
    if settings.is_enabled() {
        let test = match work.testing {
            Some(stage) => Setting::action("TvTest", t("Stop"), |root, _, cx| root.model().clone().update(cx, |model, _| model.stop_tv()))
                .text(texts::tv_stage(stage)),
            None => Setting::does("TvTest", "", |model, cx| model.test_tv(cx)).about(),
        };
        sections[0].rows.push(test.icon(Icon::PLAY).enabled(!work.searching && model.session.phase == Phase::Desktop));
    }
    sections
}

// ── entering console mode: the desktop, profiles and history ───────────────────────────────────

fn games(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let history = match &model.extras.history {
        Some(Err(_)) => Setting::page("History", t("HistoryUnreadable"), history_page).note(Tone::Bad, t("HistoryFailed")),
        Some(Ok(records)) => Setting::page("History", records.len().to_string(), history_page),
        None => Setting::page("History", "", history_page),
    };
    vec![
        Section::new("GamesSection")
            .row(Setting::page("Profiles", config.game_profiles.len().to_string(), profiles_page).about().icon(Icon::TUNE))
            .row(history.about().icon(Icon::HISTORY))
            .row(Setting::switch("KeepHistory", config.library.history_enabled, |config, on| config.library.history_enabled = on).about()),
        Section::new("DesktopSection")
            .row(Setting::switch("Quiet", config.focus_mode_enabled, |config, on| config.focus_mode_enabled = on).about().icon(Icon::QUIET))
            .row(
                Setting::switch("HideIcons", config.hide_desktop_icons, |config, on| config.hide_desktop_icons = on)
                    .about()
                    .icon(Icon::HIDDEN),
            )
            .row(Setting::switch("RestoreIcons", config.restore_desktop_icons, |config, on| config.restore_desktop_icons = on).about())
            .row(Setting::switch("ParkPointer", config.park_pointer, |config, on| config.park_pointer = on).about().icon(Icon::MOUSE)),
    ]
}

/// "3840 × 2160, 120 Hz, HDR, 60 FPS": what a profile changes.
fn profile_text(profile: &GameProfile) -> SharedString {
    let parts = [
        profile.mode.map(|mode| texts::mode(&mode).to_string()),
        profile.hdr.map(|on| t(if on { "HdrOn" } else { "HdrOff" }).to_string()),
        profile.fps_limit.map(|fps| lists::limit(fps).to_string()),
        profile.output().map(|id| profile.audio_device_name.clone().filter(|name| !name.is_empty()).unwrap_or_else(|| id.to_owned())),
    ];
    let parts: Vec<String> = parts.into_iter().flatten().collect();
    if parts.is_empty() { t("ProfileEmpty") } else { parts.join(", ").into() }
}

fn profiles_page(model: &Model) -> Vec<Section> {
    let rows = model.config.game_profiles.iter().map(|profile| {
        let key = GameKey::of(profile);
        Setting::action("Profile", "", {
            let key = key.clone();
            move |root, _, cx| root.edit_profile(key.clone(), cx)
        })
        .named(format!("profile {}", key.record_id()), texts::game(&key, Some(&profile.name)))
        .text(profile_text(profile))
        .icon(Icon::PAD)
    });
    let mut section =
        Section::new("").about(t(if model.config.game_profiles.is_empty() { "ProfilesNone" } else { "ProfilesAbout" })).rows(rows);
    section = section.row(
        Setting::choice("AddProfile", "", |model| {
            let games = model.extras.games.as_deref().unwrap_or_default();
            let new = games.iter().filter(|game| find_profile(&model.config.game_profiles, &GameKey::steam(game.app_id)).is_none());
            new.fold(Choices::new(t("AddProfile")).about(t("AddProfileAbout")).empty(t("NoGames")), |choices, game| {
                let game = game.clone();
                choices.opens(game.name.clone(), false, move |root, _, cx| root.edit_profile_of(game.app_id, game.name.clone(), cx))
            })
            .without_marks()
        })
        .icon(Icon::ADD),
    );
    vec![section]
}

impl Root {
    /// A profile exists only once something in it is set, so this opens an empty one for the game.
    fn edit_profile_of(&mut self, app_id: u32, name: String, cx: &mut Context<Self>) {
        let title = name.clone();
        let key = GameKey::steam(app_id);
        let new = GameProfile { steam_app_id: app_id, name, ..GameProfile::default() };
        self.open_sheet(super::sheets::SheetKind::Page(title.into(), std::rc::Rc::new(move |model| profile_page(model, &key, &new))), cx);
    }

    pub fn edit_profile(&mut self, key: GameKey, cx: &mut Context<Self>) {
        let Some(profile) = find_profile(&self.model().read(cx).config.game_profiles, &key).cloned() else { return };
        let title = texts::game(&key, Some(&profile.name));
        self.open_sheet(super::sheets::SheetKind::Page(title, std::rc::Rc::new(move |model| profile_page(model, &key, &profile))), cx);
    }
}

/// `before`: what the profile was when the page opened, for a game that has none (any more).
fn profile_page(model: &Model, key: &GameKey, before: &GameProfile) -> Vec<Section> {
    let saved = find_profile(&model.config.game_profiles, key);
    let profile = saved.cloned().unwrap_or_else(|| GameProfile {
        steam_app_id: before.steam_app_id,
        executable_id: before.executable_id.clone(),
        launch_arguments: before.launch_arguments.clone(),
        name: before.name.clone(),
        ..GameProfile::default()
    });
    let set = {
        let profile = profile.clone();
        move |model: &mut Model, cx: &mut Context<Model>, change: &dyn Fn(&mut GameProfile)| {
            let mut changed = profile.clone();
            change(&mut changed);
            model.change(cx, |config| put_profile(&mut config.game_profiles, changed));
        }
    };
    let same = || Some(t("ProfileInherit"));
    let screen =
        model.all_displays().into_iter().find(|display| display.screen.matches(&model.config.focus_monitor)).map(|display| display.screen);
    let mut picture = Section::new("ProfilePicture");
    if let Some(screen) = screen {
        let keep = {
            let set = set.clone();
            move |model: &mut Model, mode: Option<Mode>, cx: &mut Context<Model>| set(model, cx, &|profile| profile.mode = mode)
        };
        let (sizes, rates, now) = ((screen.clone(), keep.clone()), (screen, keep), profile.mode);
        let text = |text: SharedString, set: bool| if set { text } else { t("ProfileInherit") };
        picture = picture
            .row(Setting::choice("Resolution", text(size_text(now), now.is_some_and(|mode| mode.width > 0)), move |model| {
                lists::resolutions(&modes_of(model, &sizes.0), now, same(), sizes.1.clone())
            }))
            .row(Setting::choice("RefreshRate", text(rate_text(now), now.is_some_and(|mode| mode.frequency > 0)), move |model| {
                lists::rates(&modes_of(model, &rates.0), now, same(), rates.1.clone())
            }));
    }
    let (hdr, now) = (set.clone(), profile.hdr);
    picture = picture.row(Setting::choice(
        "Hdr",
        match now {
            None => t("ProfileInherit"),
            Some(true) => t("On"),
            Some(false) => t("Off"),
        },
        move |_| {
            [(None, "ProfileInherit"), (Some(true), "On"), (Some(false), "Off")].into_iter().fold(
                Choices::new(t("Hdr")),
                |choices, (value, name)| {
                    let set = hdr.clone();
                    choices.does(t(name), now == value, move |model, cx| set(model, cx, &|profile| profile.hdr = value))
                },
            )
        },
    ));
    let (limit, now) = (set.clone(), profile.fps_limit);
    picture = picture.row(Setting::choice("FrameLimit", now.map_or_else(|| t("ProfileInherit"), lists::limit), move |_| {
        let set = limit.clone();
        lists::limits(now, same(), move |model: &mut Model, fps, cx: &mut Context<Model>| {
            set(model, cx, &|profile| profile.fps_limit = fps)
        })
    }));
    let (sound, now) = (set.clone(), profile.output().map(str::to_owned));
    let output = match (&now, &profile.audio_device_name) {
        (None, _) => t("ProfileInherit"),
        (Some(_), Some(name)) if !name.is_empty() => name.clone().into(),
        (Some(id), _) => id.clone().into(),
    };
    let sound = Section::new("Sound").row(Setting::choice("ChooseSound", output, move |model| {
        let set = sound.clone();
        let choices = Choices::new(t("ChooseSound")).does(t("ProfileInherit"), now.is_none(), move |model, cx| {
            set(model, cx, &|profile| (profile.audio_device_id, profile.audio_device_name) = (None, None));
        });
        model.sound.iter().flat_map(|sound| &sound.outputs).fold(choices, |choices, output| {
            let (set, id, name) = (sound.clone(), output.id.clone(), output.name.clone());
            choices.does(output.name.clone(), now.as_deref() == Some(output.id.as_str()), move |model, cx| {
                set(model, cx, &|profile| (profile.audio_device_id, profile.audio_device_name) = (Some(id.clone()), Some(name.clone())));
            })
        })
    }));
    let mut sections = vec![picture, sound];
    if key.is_program() {
        let (set, value) = (set, profile.launch_arguments.clone().unwrap_or_default());
        sections.push(
            Section::new("Advanced").row(
                Setting::action(
                    "ProfileArguments",
                    if value.is_empty() { t("NotSet") } else { value.clone().into() },
                    move |root, _, cx| {
                        let set = set.clone();
                        root.write(
                            Text::new(t("ProfileArguments"), value.clone(), move |model, text, cx| {
                                set(model, cx, &|profile| profile.launch_arguments = clean_arguments(&text));
                            })
                            .about(t("ProfileArgumentsAbout"))
                            .longest(2000),
                            cx,
                        );
                    },
                )
                .about(),
            ),
        );
    }
    if saved.is_some() {
        let (key, name) = (key.clone(), profile.name.clone());
        sections.push(
            Section::new("").row(
                Setting::action("DeleteProfile", "", move |root, _, cx| {
                    let key = key.clone();
                    root.ask(
                        Ask::new("DeleteProfile", move |root, window, cx| {
                            root.close(window, cx);
                            root.model()
                                .clone()
                                .update(cx, |model, cx| model.change(cx, |config| remove_profile(&mut config.game_profiles, &key)));
                        })
                        .on("DeleteProfile", &name),
                        cx,
                    );
                })
                .icon(Icon::DELETE),
            ),
        );
    }
    sections
}

fn history_page(model: &Model) -> Vec<Section> {
    let clear = || {
        Setting::action("ClearHistory", "", |root, _, cx| {
            root.ask(
                Ask::new("ClearHistory", |root, _, cx| root.model().clone().update(cx, |model, cx| model.forget_history(None, cx))),
                cx,
            );
        })
        .icon(Icon::DELETE)
    };
    let records = match &model.extras.history {
        Some(Ok(records)) => records.as_slice(),
        // Until a damaged file is gone, no game can be added to it either.
        Some(Err(_)) => return vec![Section::new("").about(t("HistoryFailed")).row(clear())],
        None => return vec![Section::new("").row(Setting::busy("Looking", ""))],
    };
    if records.is_empty() {
        return vec![Section::new("").about(t("HistoryEmpty"))];
    }
    let mut newest: Vec<_> = records.to_vec();
    newest.sort_by_key(|record| std::cmp::Reverse(record.started_utc));
    let rows = newest
        .into_iter()
        .map(|record| {
            let when = system::date(record.started_utc, language().code).unwrap_or_default();
            let load =
                [record.cpu_percent.map(|percent| format!("CPU {percent}%")), record.gpu_percent.map(|percent| format!("GPU {percent}%"))];
            let about: Vec<String> = std::iter::once(when.clone()).chain(load.into_iter().flatten()).collect();
            let name = record.name.clone();
            Setting::action("HistoryRecord", texts::duration(record.seconds), {
                let (record, name) = (record.clone(), name.clone());
                move |root, _, cx| {
                    let record = record.clone();
                    root.ask(
                        Ask::new("DeleteRecord", move |root, _, cx| {
                            root.model().clone().update(cx, |model, cx| model.forget_history(Some(record.clone()), cx));
                        })
                        .on("DeleteRecord", &name),
                        cx,
                    );
                }
            })
            .named(format!("record {} {}", record.key, record.started_utc), name)
            .text(about.join(", "))
        })
        .collect::<Vec<_>>();
    vec![Section::new("").about(t("HistoryHelp")).rows(rows), Section::new("").row(clear())]
}

// ── controllers ────────────────────────────────────────────────────────────────────────────────

const LAYOUTS: &[(&str, &str)] = &[("auto", "Automatic"), ("xbox", "LayoutXbox"), ("playstation", "LayoutPlaystation")];
const HOME_ACTIONS: &[(&str, &str)] = &[("start", "HomeStarts"), ("show", "HomeShows")];

fn shortcut_row(model: &Model, slot: Slot) -> Setting {
    let masks = shortcuts::masks(&model.config);
    let mask = masks[slot.index()];
    let key = ["ShortcutHome", "ShortcutMenu", "ShortcutExit", "ShortcutTaskView"][slot.index()];
    let about = t(&format!("{key}About"));
    Setting::choice(key, model.shortcut_text(mask), move |model| {
        let now = shortcuts::masks(&model.config);
        let mask = now[slot.index()];
        let mut list = shortcuts::presets(slot);
        if mask != 0 && !list.contains(&mask) {
            list.insert(0, mask);
        }
        let mut choices = Choices::new(texts::shortcut(slot))
            .about(t("ShortcutAbout"))
            .set(t("ShortcutNone"), mask == 0, move |config| config.set_shortcut(slot, 0));
        for preset in list {
            // A combination another shortcut has would never reach this one.
            if preset != mask && shortcuts::find_conflict(slot, preset, &now).is_some() {
                continue;
            }
            choices = choices.set(model.shortcut_text(preset), preset == mask, move |config| config.set_shortcut(slot, preset));
        }
        choices.opens(t("ShortcutRecord"), false, move |root, _, cx| root.record_shortcut(slot, cx)).with(t("ShortcutRecordAbout"))
    })
    .text(about)
}

fn controllers(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let masks = shortcuts::masks(config);
    let mut connected = Section::new("ConnectedPads").rows(model.pads.iter().map(|pad| {
        let battery = model.batteries.iter().find(|battery| battery.id == pad.id.to_string());
        let link = t(match pad.wireless {
            Some(true) => "PadWireless",
            Some(false) => "PadWired",
            None => "PadLinkUnknown",
        });
        let value = battery
            .map(|battery| tf(if battery.charging { "BatteryCharging" } else { "BatteryAt" }, &[&battery.percent]))
            .unwrap_or_default();
        Setting::info("Pad", value).named(format!("pad {}", pad.id), pad.name.clone()).text(link).icon(Icon::PAD)
    }));
    if model.pads.is_empty() {
        connected = connected.about(t("NoControllerAbout"));
    }
    let gestures = config.guide_button_gestures;
    let short = Setting::switch_with("HomeTap", config.home_button_short_press, |model, on, cx| model.set_short_home(on, cx));
    let wake = match &model.extras.wake {
        None => Section::new("Wake").row(Setting::busy("Looking", "")),
        Some(devices) => {
            let rows = devices.iter().map(|device| {
                let id = device.id.clone();
                let kind = t(match device.kind {
                    WakeKind::XboxAdapter => "WakeAdapter",
                    WakeKind::Bluetooth => "WakeBluetooth",
                    WakeKind::Controller => "WakeController",
                });
                let icon = if device.kind == WakeKind::Bluetooth { Icon::BLUETOOTH } else { Icon::PAD };
                let row = if device.allowed {
                    Setting::info("WakeDevice", t("WakeAllowed"))
                } else {
                    Setting::does("WakeDevice", t("WakeAllow"), move |model, cx| model.allow_wake(&id, cx))
                };
                row.named(format!("wake {}", device.id), device.name.clone()).text(kind).icon(icon)
            });
            Section::new("Wake")
                .about(t(if devices.is_empty() { "WakeNone" } else { "WakeAbout" }))
                .rows(rows)
                .row(Setting::does("WakeLook", "", |model, cx| model.read_wake_devices(cx)).icon(Icon::REFRESH))
        }
    };
    let speed = config.controls.pointer_speed;
    vec![
        connected.row(Setting::action("PadTest", "", |root, _, cx| root.test_pads(cx)).text(t("PadTestRow")).icon(Icon::BUG)),
        Section::new("Buttons")
            .row(
                keyed(
                    "PadLayout",
                    &config.controller_layout,
                    LAYOUTS,
                    |config, key| config.controller_layout = key,
                    |config| &config.controller_layout,
                )
                .about(),
            )
            .row(Setting::switch("SwapConfirm", config.controls.swap_confirm, |config, on| config.controls.swap_confirm = on).about())
            .row(
                Setting::slider("PointerSpeed", (speed as f32 - 25.) / 275., format!("{speed}%"), |model, by, cx| {
                    model.change(cx, |config| {
                        config.controls.pointer_speed = (config.controls.pointer_speed as i32 + by * 25).clamp(25, 300) as u32
                    });
                })
                .about(),
            ),
        Section::new("Shortcuts")
            .about(t("ShortcutsAbout"))
            .rows(SLOTS.map(|slot| shortcut_row(model, slot)))
            .row(keyed(
                "HomeAction",
                &config.home_shortcut_action,
                HOME_ACTIONS,
                |config, key| config.home_shortcut_action = key,
                |config| &config.home_shortcut_action,
            ))
            .row(Setting::switch("PanelOutside", config.menu_outside_session, |config, on| config.menu_outside_session = on).about()),
        Section::new("GuideSection")
            .row(Setting::switch("Gestures", gestures, |config, on| config.guide_button_gestures = on).about())
            .row(if gestures {
                short.text(t("HomeTapGestures")).enabled(config.home_button_short_press)
            } else if masks[Slot::Home.index()] != GUIDE {
                short.text(t("HomeTapNeedsGuide")).enabled(config.home_button_short_press)
            } else {
                short.about()
            }),
        Section::new("MoreControllers")
            .row(
                Setting::switch("ConnectStarts", config.auto_start_on_controller, |config, on| config.auto_start_on_controller = on)
                    .about(),
            )
            .row(Setting::switch("TaskViewPad", config.task_view_play_station, |config, on| config.task_view_play_station = on).about()),
        wake,
    ]
}

// ── appearance ─────────────────────────────────────────────────────────────────────────────────

const THEMES: &[(&str, &str)] = &[("graphite", "ThemeGraphite"), ("black", "ThemeBlack"), ("light", "ThemeLight")];
const ACCENTS: &[(&str, &str)] = &[
    ("blue", "ColorBlue"),
    ("teal", "ColorTeal"),
    ("green", "ColorGreen"),
    ("amber", "ColorAmber"),
    ("coral", "ColorCoral"),
    ("violet", "ColorViolet"),
];
const SYSTEM_ON_OFF: &[(&str, &str)] = &[("system", "LikeWindows"), ("on", "On"), ("off", "Off")];
const BACKGROUNDS: &[(&str, &str)] =
    &[("auto", "BackgroundLandscape"), ("covers", "BackgroundCovers"), ("gradient", "BackgroundPlain"), ("image", "BackgroundOwn")];
const OPENINGS: &[(&str, &str)] = &[
    (boot_intro::CONSOLE, "OpeningConsole"),
    (boot_intro::X360, "OpeningX360"),
    (boot_intro::PS4, "OpeningPs4"),
    (boot_intro::NONE, "OpeningNone"),
];

fn appearance(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let look = &config.appearance;
    let (base, accent) = (Base::parse(&look.theme).key(), Accent::parse(&look.accent).key());
    let own = config.console_background == "image";
    let opening = boot_intro::picker_value(config.intro_animation, config.intro_style.as_deref());
    vec![
        Section::new("Colors")
            .row(
                keyed(
                    "Theme",
                    base,
                    THEMES,
                    |config, key| config.appearance.theme = key,
                    |config| Base::parse(&config.appearance.theme).key(),
                )
                .icon(Icon::PALETTE),
            )
            .row(keyed(
                "Accent",
                accent,
                ACCENTS,
                |config, key| config.appearance.accent = key,
                |config| Accent::parse(&config.appearance.accent).key(),
            ))
            .row(
                keyed(
                    "Contrast",
                    &look.high_contrast,
                    SYSTEM_ON_OFF,
                    |config, key| config.appearance.high_contrast = key,
                    |config| &config.appearance.high_contrast,
                )
                .about(),
            ),
        Section::new("BackgroundSection")
            .row(
                keyed(
                    "Background",
                    &config.console_background,
                    BACKGROUNDS,
                    |config, key| config.console_background = key,
                    |config| &config.console_background,
                )
                .about()
                .icon(Icon::IMAGE),
            )
            .row_if(own, || {
                Setting::action("BackgroundPick", "", |root, window, cx| {
                    root.pick(t("BackgroundPick"), (t("FilesImages"), "*.jpg;*.jpeg;*.png;*.webp;*.bmp"), window, cx, |root, path, cx| {
                        root.model()
                            .clone()
                            .update(cx, |model, cx| model.change(cx, |config| config.console_background_image = Model::path_text(path)));
                    });
                })
                .text(if config.console_background_image.is_empty() {
                    t("NotSet")
                } else {
                    config.console_background_image.clone().into()
                })
            }),
        Section::new("Reading")
            .row(
                Setting::choice("TextSize", format!("{}%", look.text_scale), |model| {
                    let now = model.config.appearance.text_scale;
                    Appearance::TEXT_SCALES.into_iter().fold(Choices::new(t("TextSize")), |choices, scale| {
                        choices.set(format!("{scale}%"), now == scale, move |config| config.appearance.text_scale = scale)
                    })
                })
                .about(),
            )
            .row(
                keyed(
                    "LessMotion",
                    &look.reduce_motion,
                    SYSTEM_ON_OFF,
                    |config, key| config.appearance.reduce_motion = key,
                    |config| &config.appearance.reduce_motion,
                )
                .about(),
            )
            .row(Setting::switch("Sounds", config.interface_sounds, |config, on| config.interface_sounds = on).about().icon(Icon::SOUND)),
        Section::new("OpeningSection")
            .row(Setting::choice("Opening", name_of(OPENINGS, opening), |model| {
                let config = &model.config;
                let now = boot_intro::picker_value(config.intro_animation, config.intro_style.as_deref());
                OPENINGS.iter().fold(Choices::new(t("Opening")).about(t("OpeningAbout")), |choices, (key, name)| {
                    choices.set(t(name), now == *key, move |config| {
                        (config.intro_animation, config.intro_style) = boot_intro::after_choice(key, config.intro_style.as_deref());
                    })
                })
            }))
            .row(Setting::switch("OpeningSound", config.intro_sound, |config, on| config.intro_sound = on).enabled(config.intro_animation))
            .row(
                Setting::action("OpeningShow", "", |root, window, cx| {
                    root.close_all(window, cx);
                    root.show_intro(cx);
                })
                .icon(Icon::PLAY)
                .enabled(config.intro_animation),
            ),
    ]
}

// ── starting with Windows, accounts ────────────────────────────────────────────────────────────

fn startup(model: &Model) -> Vec<Section> {
    let config = &model.config;
    let starts = model.account.as_ref().map(|account| account.starts);
    let on = matches!(starts, Some(StartsWithWindows::Yes | StartsWithWindows::TurnedOffInWindows));
    let row = Setting::switch_with("StartWithWindows", on, |model, on, cx| model.set_starts_with_windows(on, cx))
        .about()
        .icon(Icon::WINDOWS)
        .enabled(starts.is_some());
    let row = if starts == Some(StartsWithWindows::TurnedOffInWindows) { row.note(Tone::Caution, t("StartTurnedOff")) } else { row };
    let open_as = |open: OpenAs| {
        t(match open {
            OpenAs::Window => "OpenWindow",
            OpenAs::Minimized => "OpenMinimized",
            OpenAs::Tray => "OpenTray",
        })
    };
    vec![
        Section::new("WithWindows")
            .row(row)
            .row_if(starts == Some(StartsWithWindows::TurnedOffInWindows), || {
                Setting::does("StartSettings", "", |model, _| model.open("ms-settings:startupapps")).icon(Icon::OPEN)
            })
            .row(
                Setting::choice("OpenAs", open_as(config.startup.open_as), move |model| {
                    let now = model.config.startup.open_as;
                    [OpenAs::Tray, OpenAs::Minimized, OpenAs::Window].into_iter().fold(Choices::new(t("OpenAs")), |choices, open| {
                        choices.set(open_as(open), now == open, move |config| config.startup.open_as = open)
                    })
                })
                .about()
                .enabled(on),
            )
            .row(
                Setting::switch("EnterAtStart", config.startup.enter_automatically, |config, on| config.startup.enter_automatically = on)
                    .about()
                    .enabled(on || config.startup.enter_automatically),
            ),
        Section::new("AfterInterruption").row(
            Setting::switch("RecoverAtStart", config.startup.recover_automatically, |config, on| config.startup.recover_automatically = on)
                .about()
                .icon(Icon::RESTORE),
        ),
        Section::new("WindowSection")
            .row(Setting::switch("CloseToTray", config.minimize_to_tray, |config, on| config.minimize_to_tray = on).about()),
    ]
}

fn accounts(model: &Model) -> Vec<Section> {
    let mut this = Section::new("ThisAccount");
    if let Some(account) = &model.account {
        let kind = t(match account.kind {
            Account::Standard => "AccountStandard",
            Account::Administrator => "AccountAdministrator",
            Account::Elevated => "AccountElevated",
        });
        this = this.row(Setting::info("Account", kind).named("account", account.name.clone()).icon(Icon::PERSON));
        if account.kind == Account::Elevated {
            this = this.banner(Some(Banner::new(Tone::Caution, t("Elevated"), t("ElevatedAbout"))));
        }
    }
    vec![
        this.about(t("AccountsAbout")),
        Section::new("OtherAccount").about(t("OtherAccountAbout")).row(
            Setting::action("SwitchAccount", "", |root, _, cx| {
                let pc = root.model().read(cx).pc.clone();
                drop(crate::model::work("lock", move || pc.lock()));
            })
            .about()
            .icon(Icon::SWITCH_USER)
            .enabled(model.session.phase == Phase::Desktop),
        ),
    ]
}

// ── the app itself ─────────────────────────────────────────────────────────────────────────────

fn languages(model: &Model) -> Choices {
    let now = model.config.app_language.clone();
    let choices = Choices::new(t("Language")).set(t("LikeWindows"), now.is_empty(), |config| config.app_language.clear());
    i18n::LANGUAGES.iter().fold(choices, |choices, language| {
        choices.set(language.name, now == language.code, move |config| config.app_language = language.code.to_owned())
    })
}

fn update_rows(model: &Model) -> Section {
    let version = format!("{} ({})", crate::VERSION, t(if model.is_portable() { "KindPortable" } else { "KindInstalled" }));
    let check = Setting::does("CheckNow", "", |model, cx| model.check_for_update(true, cx)).icon(Icon::UPDATE);
    let mut section = Section::new("Updates");
    let mut banner = None;
    let check = match &model.extras.updating {
        Updating::Idle => check,
        Updating::Checking => Setting::busy("CheckNow", t("Looking")).icon(Icon::UPDATE),
        Updating::Latest => check.note(Tone::Good, t("UpToDate")),
        Updating::Failed(problem) => check.note(Tone::Bad, problem.as_ref().map_or_else(|| t("UpdateCheckFailed"), texts::update_problem)),
        Updating::Downloading(update, share) => {
            Setting::busy("CheckNow", tf("Downloading", &[&((share * 100.) as u32)])).text(update.version.clone()).icon(Icon::DOWNLOAD)
        }
        Updating::Installing(update) => Setting::busy("CheckNow", t("Installing")).text(update.version.clone()).icon(Icon::DOWNLOAD),
        Updating::Available(update) => {
            let name = if update.prerelease { tf("VersionTest", &[&update.version]) } else { update.version.clone().into() };
            let busy = model.session.phase != Phase::Desktop;
            let mut text = model.update_note().map(SharedString::from).unwrap_or_default();
            if busy {
                text = t("UpdateAfterSession");
            }
            let (page, skipped) = (update.page.clone(), update.version.clone());
            let mut offer = Banner::new(Tone::Neutral, tf("UpdateAvailable", &[&name]), text);
            if !busy {
                offer = offer.action(if update.asset.is_some() { "UpdateNow" } else { "UpdateDownload" }, |root, _, cx| {
                    root.model().clone().update(cx, |model, cx| model.install_update(cx));
                });
            }
            offer = offer.action("UpdateNotes", move |root, _, cx| root.model().read(cx).open(&page));
            if model.has_update() {
                offer = offer.action("UpdateSkip", move |root, _, cx| {
                    let skipped = skipped.clone();
                    root.model().clone().update(cx, |model, cx| model.change(cx, |config| config.skipped_update_version = skipped));
                });
            }
            banner = Some(offer);
            check
        }
    };
    section = section.banner(banner);
    section
        .row(Setting::info("Version", version))
        .row(check)
        .row(Setting::switch("CheckUpdates", model.config.check_updates, |config, on| config.check_updates = on).about())
        .row(Setting::switch("TestVersions", model.config.beta_updates, |config, on| config.beta_updates = on).about())
}

fn general(model: &Model) -> Vec<Section> {
    let language = i18n::LANGUAGES
        .iter()
        .find(|language| language.code == model.config.app_language)
        .map_or_else(|| t("LikeWindows"), |language| language.name.into());
    vec![
        Section::new("").row(Setting::choice("Language", language, languages).icon(Icon::LANGUAGE)),
        update_rows(model),
        Section::new("Help")
            .row(Setting::action("SetupAgain", "", |root, _, cx| root.open_setup(cx)).about().icon(Icon::TUNE))
            .row(Setting::does("DesktopShortcut", "", |model, cx| model.create_desktop_shortcut(cx)).about().icon(Icon::LAUNCH))
            .row(Setting::does("Feedback", "", |model, _| model.send_feedback()).about().icon(Icon::FEEDBACK))
            .row(
                Setting::does("Guide", "", |model, _| {
                    let page = guide();
                    model.open(&format!("https://github.com/{}/blob/main/{page}", cm_core::update::REPOSITORY));
                })
                .icon(Icon::HELP),
            )
            .row(Setting::does("License", "AGPL-3.0", |model, _| {
                model.open(&format!("https://github.com/{}/blob/main/LICENSE", cm_core::update::REPOSITORY));
            })),
    ]
}

/// The guide exists in every language of the app; the English one has no code in its name.
fn guide() -> String {
    match language().code {
        "en-US" => "docs/GUIDE.md".into(),
        code => format!("docs/GUIDE.{code}.md"),
    }
}

/// The category the first start leads to for turning a TV on.
pub const TV: &str = "Tv";

fn advanced(model: &Model) -> Vec<Section> {
    let desktop = model.session.phase == Phase::Desktop;
    let report = Setting::action("Report", "", |root, _, cx| {
        root.model().clone().update(cx, |model, cx| {
            model.extras.report = None;
            model.make_report(cx);
        });
        root.open_sheet(super::sheets::SheetKind::Page(t("Report"), std::rc::Rc::new(report_page)), cx);
    });
    vec![
        Section::new("Rescue")
            .row(Setting::info("EmergencyKey", "Ctrl + Alt + Shift + R").about().icon(Icon::KEYBOARD))
            .row(
                Setting::does("TurnOnScreens", "", |model, _| model.engine.send(Command::TurnOnScreens))
                    .about()
                    .icon(Icon::MONITOR)
                    .enabled(desktop),
            )
            .row(
                Setting::does("AskPictureAgain", "", |model, cx| {
                    model.change(cx, |config| {
                        config.confirmed_setup.clear();
                        config.confirmed_pictures.clear();
                    });
                    model.say(Tone::Good, t("AskPictureAgainDone"), cx);
                })
                .about(),
            ),
        Section::new("Diagnostics")
            .row(report.about().icon(Icon::DOCUMENT))
            .row(Setting::does("OpenDataFolder", "", |model, _| model.open_data_folder()).about().icon(Icon::FOLDER)),
        Section::new("").row(
            Setting::does("QuitApp", "", |model, cx| {
                model.quitting = true;
                cx.notify();
            })
            .text(t(if desktop { "QuitAppAbout" } else { "QuitAppSession" }))
            .icon(Icon::POWER),
        ),
    ]
}

fn report_page(model: &Model) -> Vec<Section> {
    let Some(report) = model.extras.report.clone() else {
        return vec![Section::new("").row(Setting::busy("Looking", ""))];
    };
    vec![
        Section::new("")
            .about(t("ReportHelp"))
            .row(Setting::does("ReportCopy", "", |model, cx| model.copy_report(cx)).icon(Icon::COPY))
            .row(Setting::does("ReportSave", "", |model, cx| model.save_report(cx)).icon(Icon::DOWNLOAD)),
        Section::new("ReportText").about(report),
    ]
}
