//! One line of text, typed with a keyboard (input methods included) or put in by the on-screen one.
//!
//! The text layout and input handling follow GPUI's `input` example (Apache-2.0).

use std::ops::Range;

use gpui::{
    App, AppContext, Bounds, ClipboardItem, Context, ElementId, ElementInputHandler, Entity, EntityInputHandler, FocusHandle,
    GlobalElementId, Hsla, InspectorElementId, InteractiveElement, KeyDownEvent, LayoutId, MouseButton, MouseDownEvent, MouseMoveEvent,
    PaintQuad, ParentElement, Pixels, Point, Role, ShapedLine, SharedString, Stateful, StatefulInteractiveElement, Style, Styled,
    TextAlign, TextRun, UTF16Selection, UnderlineStyle, Window, div, fill, point, px, relative, rems, size,
};

use crate::{
    icon::Icon,
    kit::{Spot, Ui},
    theme::{Type, radius},
};

pub struct TextField {
    text: SharedString,
    placeholder: SharedString,
    /// Bytes. The cursor is its end, or its start when `reversed`.
    selection: Range<usize>,
    reversed: bool,
    marked: Option<Range<usize>>,
    line: Option<ShapedLine>,
    bounds: Bounds<Pixels>,
    /// How far a text longer than the field is moved to the left.
    shift: Pixels,
    dragging: bool,
    longest: usize,
    focus: FocusHandle,
}

impl TextField {
    /// `name`: the control's name in this window (see [`Ui::field`]).
    pub fn new(
        ui: &crate::Nav,
        name: &'static str,
        text: &str,
        placeholder: impl Into<SharedString>,
        longest: usize,
        cx: &mut App,
    ) -> Entity<Self> {
        let focus = ui.handle(&name.into(), cx);
        let text = SharedString::from(text.to_owned());
        let end = text.len();
        cx.new(|_| Self {
            text,
            placeholder: placeholder.into(),
            selection: end..end,
            reversed: false,
            marked: None,
            line: None,
            bounds: Bounds::default(),
            shift: px(0.),
            dragging: false,
            longest,
            focus,
        })
    }

    pub fn text(&self) -> &str {
        &self.text
    }

    pub fn set(&mut self, text: &str, window: &mut Window, cx: &mut Context<Self>) {
        self.selection = 0..self.text.len();
        self.marked = None;
        self.replace_text_in_range(None, text, window, cx);
    }

    /// Types something at the cursor.
    pub fn insert(&mut self, text: &str, window: &mut Window, cx: &mut Context<Self>) {
        self.replace_text_in_range(None, text, window, cx);
    }

    /// Deletes the selection, or what is before the cursor.
    pub fn erase(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if self.selection.is_empty() {
            self.selection.start = self.before(self.cursor());
        }
        self.replace_text_in_range(None, "", window, cx);
    }

    fn cursor(&self) -> usize {
        if self.reversed { self.selection.start } else { self.selection.end }
    }

    fn before(&self, at: usize) -> usize {
        self.text[..at].char_indices().next_back().map_or(0, |(index, _)| index)
    }

    fn after(&self, at: usize) -> usize {
        self.text[at..].chars().next().map_or(at, |c| at + c.len_utf8())
    }

    fn go(&mut self, to: usize, select: bool, window: &Window, cx: &mut Context<Self>) {
        if select {
            let anchor = if self.reversed { self.selection.end } else { self.selection.start };
            self.reversed = to < anchor;
            self.selection = to.min(anchor)..to.max(anchor);
        } else {
            self.reversed = false;
            self.selection = to..to;
        }
        window.notify_text_selection_changed(&self.focus);
        cx.notify();
    }

    fn at(&self, position: Point<Pixels>) -> usize {
        let Some(line) = &self.line else { return 0 };
        line.closest_index_for_x(position.x - self.bounds.left() + self.shift).min(self.text.len())
    }

    /// Returns true when the key was for the text.
    fn key(&mut self, event: &KeyDownEvent, window: &mut Window, cx: &mut Context<Self>) -> bool {
        let (key, held) = (event.keystroke.key.as_str(), event.keystroke.modifiers);
        let (start, end) = (self.selection.start, self.selection.end);
        let collapse = !self.selection.is_empty() && !held.shift;
        match key {
            "a" if held.control && !held.alt => {
                self.reversed = false;
                self.selection = 0..self.text.len();
                window.notify_text_selection_changed(&self.focus);
                cx.notify();
            }
            "c" | "x" if held.control && !held.alt => {
                if start < end {
                    cx.write_to_clipboard(ClipboardItem::new_string(self.text[start..end].to_owned()));
                    if key == "x" {
                        self.replace_text_in_range(None, "", window, cx);
                    }
                }
            }
            "v" if held.control && !held.alt => {
                if let Some(text) = cx.read_from_clipboard().and_then(|item| item.text()) {
                    self.replace_text_in_range(None, &text, window, cx);
                }
            }
            "backspace" => self.erase(window, cx),
            "delete" => {
                if start == end {
                    self.selection.end = self.after(end);
                }
                self.replace_text_in_range(None, "", window, cx);
            }
            // At either end the arrows belong to the page again.
            "left" if collapse => self.go(start, false, window, cx),
            "right" if collapse => self.go(end, false, window, cx),
            "left" if self.cursor() > 0 => self.go(self.before(self.cursor()), held.shift, window, cx),
            "right" if self.cursor() < self.text.len() => self.go(self.after(self.cursor()), held.shift, window, cx),
            "home" => self.go(0, held.shift, window, cx),
            "end" => self.go(self.text.len(), held.shift, window, cx),
            // Space presses every other control. Here it is a letter.
            "space" if !held.control && !held.alt => self.insert(" ", window, cx),
            _ => return false,
        }
        true
    }

    fn to_utf16(&self, at: usize) -> usize {
        self.text[..at].encode_utf16().count()
    }

    /// The byte a position in UTF-16 units stands for.
    fn byte_at(&self, at: usize) -> usize {
        let mut units = 0;
        for (index, c) in self.text.char_indices() {
            if units >= at {
                return index;
            }
            units += c.len_utf16();
        }
        self.text.len()
    }

    fn range_from_utf16(&self, range: &Range<usize>) -> Range<usize> {
        self.byte_at(range.start)..self.byte_at(range.end)
    }

    fn range_to_utf16(&self, range: &Range<usize>) -> Range<usize> {
        self.to_utf16(range.start)..self.to_utf16(range.end)
    }
}

impl EntityInputHandler for TextField {
    fn text_for_range(
        &mut self,
        range: Range<usize>,
        actual: &mut Option<Range<usize>>,
        _: &mut Window,
        _: &mut Context<Self>,
    ) -> Option<String> {
        let range = self.range_from_utf16(&range);
        actual.replace(self.range_to_utf16(&range));
        Some(self.text[range].to_owned())
    }

    fn selected_text_range(&mut self, _: bool, _: &mut Window, _: &mut Context<Self>) -> Option<UTF16Selection> {
        Some(UTF16Selection { range: self.range_to_utf16(&self.selection), reversed: self.reversed })
    }

    fn set_selected_text_range(&mut self, range: Range<usize>, window: &mut Window, cx: &mut Context<Self>) {
        self.selection = self.range_from_utf16(&range);
        self.reversed = false;
        window.notify_text_selection_changed(&self.focus);
        cx.notify();
    }

    fn text_length_utf16(&mut self, _: &mut Window, _: &mut Context<Self>) -> Option<usize> {
        Some(self.text.encode_utf16().count())
    }

    fn marked_text_range(&self, _: &mut Window, _: &mut Context<Self>) -> Option<Range<usize>> {
        self.marked.as_ref().map(|range| self.range_to_utf16(range))
    }

    fn unmark_text(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        self.marked = None;
        window.notify_text_input_changed(&self.focus);
        cx.notify();
    }

    fn replace_text_in_range(&mut self, range: Option<Range<usize>>, new: &str, window: &mut Window, cx: &mut Context<Self>) {
        let range =
            range.map(|range| self.range_from_utf16(&range)).or_else(|| self.marked.take()).unwrap_or_else(|| self.selection.clone());
        // One line, and never longer than its setting can be.
        let room = self.longest.saturating_sub(self.text.chars().count() - self.text[range.clone()].chars().count());
        let new: String = new.chars().filter(|c| !c.is_control()).take(room).collect();
        self.text = format!("{}{new}{}", &self.text[..range.start], &self.text[range.end..]).into();
        let end = range.start + new.len();
        self.selection = end..end;
        self.reversed = false;
        self.marked = None;
        window.notify_text_input_changed(&self.focus);
        cx.notify();
    }

    fn replace_and_mark_text_in_range(
        &mut self,
        range: Option<Range<usize>>,
        new: &str,
        selected: Option<Range<usize>>,
        window: &mut Window,
        cx: &mut Context<Self>,
    ) {
        let range =
            range.map(|range| self.range_from_utf16(&range)).or_else(|| self.marked.clone()).unwrap_or_else(|| self.selection.clone());
        self.text = format!("{}{new}{}", &self.text[..range.start], &self.text[range.end..]).into();
        let end = range.start + new.len();
        self.marked = (!new.is_empty()).then_some(range.start..end);
        let base = self.to_utf16(range.start);
        self.selection = selected.map_or(end..end, |selected| {
            let inside = self.range_from_utf16(&(base + selected.start..base + selected.end));
            inside.start.min(end)..inside.end.min(end)
        });
        self.reversed = false;
        window.notify_text_input_changed(&self.focus);
        cx.notify();
    }

    fn bounds_for_range(
        &mut self,
        range: Range<usize>,
        bounds: Bounds<Pixels>,
        _: &mut Window,
        _: &mut Context<Self>,
    ) -> Option<Bounds<Pixels>> {
        let line = self.line.as_ref().filter(|line| line.text == self.text)?;
        let range = self.range_from_utf16(&range);
        let x = |at| bounds.left() + line.x_for_index(at) - self.shift;
        Some(Bounds::from_corners(point(x(range.start), bounds.top()), point(x(range.end), bounds.bottom())))
    }

    fn character_index_for_point(&mut self, position: Point<Pixels>, _: &mut Window, _: &mut Context<Self>) -> Option<usize> {
        let at = self.at(position);
        Some(self.to_utf16(at))
    }
}

struct Line {
    field: Entity<TextField>,
    text: Hsla,
    faint: Hsla,
    accent: Hsla,
}

struct Ready {
    line: ShapedLine,
    shift: Pixels,
    selection: Option<PaintQuad>,
    cursor: Option<PaintQuad>,
}

impl gpui::Element for Line {
    type RequestLayoutState = ();
    type PrepaintState = Option<Ready>;

    fn id(&self) -> Option<ElementId> {
        None
    }

    fn source_location(&self) -> Option<&'static std::panic::Location<'static>> {
        None
    }

    fn request_layout(
        &mut self,
        _: Option<&GlobalElementId>,
        _: Option<&InspectorElementId>,
        window: &mut Window,
        cx: &mut App,
    ) -> (LayoutId, ()) {
        let mut style = Style::default();
        style.size.width = relative(1.).into();
        style.size.height = window.line_height().into();
        (window.request_layout(style, [], cx), ())
    }

    fn prepaint(
        &mut self,
        _: Option<&GlobalElementId>,
        _: Option<&InspectorElementId>,
        bounds: Bounds<Pixels>,
        _: &mut (),
        window: &mut Window,
        cx: &mut App,
    ) -> Self::PrepaintState {
        let field = self.field.read(cx);
        let (text, color) = if field.text.is_empty() { (field.placeholder.clone(), self.faint) } else { (field.text.clone(), self.text) };
        let style = window.text_style();
        let run = |length: usize, underlined: bool| TextRun {
            len: length,
            font: style.font(),
            color,
            background_color: None,
            underline: underlined.then_some(UnderlineStyle { color: Some(color), thickness: px(1.), wavy: false }),
            strikethrough: None,
        };
        let runs: Vec<TextRun> = match field.marked.clone().filter(|_| !field.text.is_empty()) {
            Some(marked) => vec![run(marked.start, false), run(marked.len(), true), run(text.len() - marked.end, false)],
            None => vec![run(text.len(), false)],
        };
        let runs: Vec<TextRun> = runs.into_iter().filter(|run| run.len > 0).collect();
        let line = window.text_system().shape_line(text, style.font_size.to_pixels(window.rem_size()), &runs, None);
        let cursor = if field.text.is_empty() { px(0.) } else { line.x_for_index(field.cursor()) };
        let width = bounds.size.width - px(2.);
        let shift = field.shift.clamp((cursor - width).max(px(0.)), cursor);
        let place = |x: Pixels| bounds.left() + x - shift;
        let selection = (!field.selection.is_empty() && !field.text.is_empty()).then(|| {
            let (from, to) = (line.x_for_index(field.selection.start), line.x_for_index(field.selection.end));
            fill(Bounds::from_corners(point(place(from), bounds.top()), point(place(to), bounds.bottom())), self.accent.opacity(0.35))
        });
        let thick = window.rem_size() * 0.1;
        let caret = fill(Bounds::new(point(place(cursor), bounds.top()), size(thick, bounds.size.height)), self.accent);
        Some(Ready { line, shift, selection, cursor: field.focus.is_focused(window).then_some(caret) })
    }

    fn paint(
        &mut self,
        _: Option<&GlobalElementId>,
        _: Option<&InspectorElementId>,
        bounds: Bounds<Pixels>,
        _: &mut (),
        ready: &mut Self::PrepaintState,
        window: &mut Window,
        cx: &mut App,
    ) {
        let Some(Ready { line, shift, selection, cursor }) = ready.take() else { return };
        let focus = self.field.read(cx).focus.clone();
        window.handle_input(&focus, ElementInputHandler::new(bounds, self.field.clone()), cx);
        window.with_content_mask(Some(gpui::ContentMask { bounds }), |window| {
            if let Some(selection) = selection {
                window.paint_quad(selection);
            }
            let origin = point(bounds.left() - shift, bounds.top());
            let _ = line.paint(origin, window.line_height(), TextAlign::Left, None, window, cx);
            if let Some(cursor) = cursor {
                window.paint_quad(cursor);
            }
        });
        self.field.update(cx, |field, _| {
            field.line = Some(line);
            field.bounds = bounds;
            field.shift = shift;
        });
    }
}

impl Ui {
    /// A text field. `spot` carries the name the field was made with.
    pub fn field(&self, spot: Spot, icon: Option<Icon>, field: &Entity<TextField>, cx: &App) -> Stateful<gpui::Div> {
        let theme = &self.theme;
        let line = Line { field: field.clone(), text: theme.text, faint: theme.muted, accent: theme.accent };
        let (text, placeholder) = (field.read(cx).text.clone(), field.read(cx).placeholder.clone());
        let body = div()
            .w_full()
            .h(rems(3.))
            .px_4()
            .flex()
            .items_center()
            .gap_3()
            .rounded(radius::control())
            .bg(if theme.light { theme.surface } else { theme.background })
            .border_1()
            .border_color(theme.muted.opacity(0.6))
            .body()
            .text_color(theme.text)
            .children(icon.map(|icon| icon.sized(1.25).text_color(theme.muted)))
            .child(div().flex_1().min_w_0().child(line));
        let (keys, down, drag) = (field.clone(), field.clone(), field.clone());
        let (up, out) = (field.clone(), field.clone());
        self.control(spot.role(Role::TextInput), body, cx)
            .aria_value(text)
            .aria_placeholder(placeholder)
            .cursor_text()
            // Before anything else sees them: what the field takes neither moves the focus nor presses it.
            .capture_key_down(move |event, window, cx| {
                if keys.update(cx, |field, cx| field.key(event, window, cx)) {
                    window.prevent_default();
                    cx.stop_propagation();
                }
            })
            .on_mouse_down(MouseButton::Left, move |event: &MouseDownEvent, window, cx| {
                down.update(cx, |field, cx| {
                    field.dragging = true;
                    let at = field.at(event.position);
                    field.go(at, event.modifiers.shift, window, cx);
                });
            })
            .on_mouse_move(move |event: &MouseMoveEvent, window, cx| {
                drag.update(cx, |field, cx| {
                    if field.dragging {
                        let at = field.at(event.position);
                        field.go(at, true, window, cx);
                    }
                });
            })
            .on_mouse_up(MouseButton::Left, move |_, _, cx| up.update(cx, |field, _| field.dragging = false))
            .on_mouse_up_out(MouseButton::Left, move |_, _, cx| out.update(cx, |field, _| field.dragging = false))
    }
}
