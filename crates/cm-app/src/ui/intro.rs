//! The opening: a few seconds that cover the window, drawn from plain shapes. Any press ends it, and
//! with reduced motion it is a still picture.

use std::{f32::consts::TAU, time::Duration};

use cm_core::boot_intro::{self, PS4, X360};
use cm_ui::{Type, motion::ease_out};
use gpui::{
    Animation, AnimationExt, AnyElement, Bounds, Context, Hsla, InteractiveElement, IntoElement, ParentElement, PathBuilder, Pixels, Point,
    Styled, Window, canvas, div, hsla, linear_color_stop, linear_gradient, point, px, quad, rems, size, transparent_black,
};

use crate::{
    sound::Sound,
    ui::{Draw, Host, root::Root},
};

const FADE: Duration = Duration::from_millis(300);

pub struct Intro {
    style: &'static str,
    id: usize,
}

impl Root {
    /// Plays the opening set in System, also when it is only asked for to see it.
    pub fn show_intro(&mut self, cx: &mut Context<Self>) {
        // A share of the clock is random enough for a surprise now and then.
        let roll = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0.5, |now| now.subsec_micros() as f64 / 1e6);
        let model = self.model().clone();
        let config = &model.read(cx).config;
        let style = boot_intro::pick_for_opening(config.intro_style.as_deref(), roll);
        if boot_intro::should_play_sound(true, config.intro_sound) {
            model.read(cx).sounds.play(Sound::Opening(style));
        }
        self.count += 1;
        let id = self.count;
        self.intro = Some(Intro { style, id });
        let stay = if cx.reduce_motion() { Duration::from_millis(1200) } else { length(style) };
        cx.spawn(async move |this, cx| {
            cx.background_executor().timer(stay).await;
            let _ = this.update(cx, |root, cx| {
                // Its sound may ring out after the picture.
                if root.intro.as_ref().is_some_and(|intro| intro.id == id) {
                    root.intro = None;
                    cx.notify();
                }
            });
        })
        .detach();
        cx.notify();
    }
}

fn length(style: &str) -> Duration {
    boot_intro::minimum_shown(Some(style)) + FADE
}

impl Intro {
    pub fn view(&self, draw: &Draw<Root>) -> AnyElement {
        let theme = &draw.ui.theme;
        let (style, accent, still) = (self.style, theme.accent, draw.cx.reduce_motion());
        let total = length(style).as_secs_f32();
        let (behind, text) = match style {
            X360 => (hsla(0.28, 0.12, 0.95, 1.), hsla(0.3, 0.1, 0.22, 1.)),
            PS4 => (hsla(0.6, 0.75, 0.16, 1.), hsla(0., 0., 1., 1.)),
            _ => (theme.background, theme.text),
        };
        let page = div()
            .id(("intro", self.id))
            .occlude()
            .absolute()
            .inset_0()
            .bg(behind)
            .text_color(text)
            .flex()
            .flex_col()
            .items_center()
            .justify_center();
        let page = if style == PS4 {
            page.bg(linear_gradient(200., linear_color_stop(hsla(0.59, 0.8, 0.3, 1.), 0.), linear_color_stop(hsla(0.63, 0.8, 0.1, 1.), 1.)))
        } else {
            page
        };
        page.with_animation(("opening", self.id), Animation::new(length(style)), move |page, share| {
            // Standing still, it shows the moment everything is there.
            let now = if still { total - FADE.as_secs_f32() } else { share * total };
            let gone = if still { 1. } else { ((total - now) / FADE.as_secs_f32()).clamp(0., 1.) };
            let name_at = match style {
                X360 => 3.8,
                PS4 => 1.4,
                _ => 0.6,
            };
            let name = part(now, name_at, 0.6);
            page.opacity(gone)
                .child(
                    canvas(
                        |_, _, _| (),
                        move |bounds, (), window, _| match style {
                            X360 => orb(bounds, now, window),
                            PS4 => waves(bounds, now, window),
                            _ => screen(bounds, now, accent, text, window),
                        },
                    )
                    .absolute()
                    .inset_0()
                    .size_full(),
                )
                .child(div().mt(rems(20.)).hero().opacity(name).child("Console Mode"))
        })
        .into_any_element()
    }
}

/// How far something that starts at `from` and takes `length` seconds has come.
fn part(now: f32, from: f32, length: f32) -> f32 {
    ease_out(((now - from) / length).clamp(0., 1.))
}

fn on_circle(center: Point<Pixels>, radius: Pixels, turn: f32) -> Point<Pixels> {
    let angle = turn * TAU;
    point(center.x + radius * angle.cos(), center.y + radius * angle.sin())
}

fn disc(center: Point<Pixels>, radius: Pixels, color: Hsla, window: &mut Window) {
    let bounds = Bounds::centered_at(center, size(radius * 2., radius * 2.));
    window.paint_quad(quad(bounds, radius, color, px(0.), transparent_black(), gpui::BorderStyle::Solid));
}

/// Console Mode's own: a line of light opens into a screen, and the desk's lamp goes out under it.
fn screen(bounds: Bounds<Pixels>, now: f32, accent: Hsla, text: Hsla, window: &mut Window) {
    let unit = bounds.size.height / 100.;
    let center = point(bounds.center().x, bounds.center().y - unit * 6.);
    let (wide, high) = (part(now, 0., 0.45), part(now, 0.35, 0.5));
    let (width, height) = (unit * 44. * wide, (unit * 25. * high).max(unit * 0.5));
    let area = Bounds::centered_at(center, size(width, height));
    let glow = Bounds::centered_at(center, size(width + unit * 10. * high, height + unit * 10. * high));
    window.paint_quad(quad(glow, unit * 6., accent.opacity(0.1 * high), px(0.), transparent_black(), gpui::BorderStyle::Solid));
    window.paint_quad(quad(
        area,
        unit * 1.6 * high,
        accent.opacity(0.22 + 0.5 * (1. - high)),
        unit * 0.5,
        accent,
        gpui::BorderStyle::Solid,
    ));
    let foot = part(now, 0.75, 0.4);
    if foot > 0. {
        let stand = Bounds::centered_at(point(center.x, center.y + unit * 15.5), size(unit * 16. * foot, unit * 0.7));
        window.paint_quad(quad(stand, unit * 0.35, text.opacity(0.7 * foot), px(0.), transparent_black(), gpui::BorderStyle::Solid));
    }
}

/// Ribbons spiral into an orb, which flashes as the sound ends.
fn orb(bounds: Bounds<Pixels>, now: f32, window: &mut Window) {
    let unit = bounds.size.height / 100.;
    let center = point(bounds.center().x, bounds.center().y - unit * 6.);
    let gather = part(now, 0., 3.6);
    for ribbon in 0..5 {
        let share = ribbon as f32 / 5.;
        let color = hsla(0.27 + 0.03 * share, 0.62, 0.42 + 0.06 * share, 0.55 * (1. - part(now, 3.5, 0.5)));
        let mut path = PathBuilder::stroke(unit * (0.5 + 0.9 * gather));
        for step in 0..=48 {
            let along = step as f32 / 48.;
            // The far end flies in; the near one already circles the orb.
            let radius = unit * (12. + 95. * along * along * (1. - gather));
            let turn = share + now * 0.28 + along * (0.35 + 0.65 * gather);
            let at = on_circle(center, radius, turn);
            if step == 0 { path.move_to(at) } else { path.line_to(at) }
        }
        if let Ok(path) = path.build() {
            window.paint_path(path, color);
        }
    }
    let body = part(now, 1.2, 2.4);
    let flash = part(now, 3.7, 0.12) * (1. - part(now, 3.85, 0.9));
    for ring in (0..6).rev() {
        let share = ring as f32 / 5.;
        disc(center, unit * (11. * body) * (0.55 + 0.45 * share), hsla(0.28, 0.6, 0.78 - 0.34 * share, body * 0.5), window);
    }
    if flash > 0. {
        disc(center, unit * (14. + 90. * flash), hsla(0.25, 0.4, 0.99, 0.75 * flash), window);
    }
}

/// Slow waves of light, with sparks rising through them.
fn waves(bounds: Bounds<Pixels>, now: f32, window: &mut Window) {
    let (width, height) = (bounds.size.width, bounds.size.height);
    let shown = part(now, 0., 1.2);
    for wave in 0..5 {
        let share = wave as f32 / 5.;
        let mut path = PathBuilder::stroke(height * (0.0015 + 0.0015 * share));
        for step in 0..=60 {
            let along = step as f32 / 60.;
            let lift = (along * TAU * (0.8 + share * 0.5) + now * (0.5 + share * 0.3) + share * 4.).sin();
            let at = point(bounds.left() + width * along, bounds.top() + height * (0.62 + 0.05 * share + 0.07 * lift * shown));
            if step == 0 { path.move_to(at) } else { path.line_to(at) }
        }
        if let Ok(path) = path.build() {
            window.paint_path(path, hsla(0.56, 0.8, 0.72, (0.5 - 0.07 * wave as f32) * shown));
        }
    }
    for spark in 0..36 {
        // Each has its own place and pace, the same every time.
        let seed = (spark as f32 * 0.618_034).fract();
        let other = (spark as f32 * 0.754_877).fract();
        let rise = (other + now * (0.06 + 0.08 * seed)).fract();
        let at = point(bounds.left() + width * seed, bounds.bottom() - height * rise);
        disc(at, height * (0.0015 + 0.003 * other), hsla(0.55, 0.7, 0.85, 0.6 * shown * (rise * std::f32::consts::PI).sin()), window);
    }
}
