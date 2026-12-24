//! Key presses sent to the program in front.

use cm_core::task_view_keys::TaskViewKey;
use windows::Win32::UI::Input::KeyboardAndMouse::*;

/// Presses these keys in order and lets them go in reverse.
pub(crate) fn press(keys: &[VIRTUAL_KEY]) {
    let event = |key: &VIRTUAL_KEY, up: bool| {
        let mut flags =
            if matches!(*key, VK_LWIN | VK_LEFT | VK_RIGHT | VK_UP | VK_DOWN) { KEYEVENTF_EXTENDEDKEY } else { KEYBD_EVENT_FLAGS(0) };
        if up {
            flags |= KEYEVENTF_KEYUP;
        }
        INPUT { r#type: INPUT_KEYBOARD, Anonymous: INPUT_0 { ki: KEYBDINPUT { wVk: *key, dwFlags: flags, ..Default::default() } } }
    };
    let events: Vec<INPUT> = keys.iter().map(|k| event(k, false)).chain(keys.iter().rev().map(|k| event(k, true))).collect();
    // SAFETY: complete events; every key pressed is also let go.
    unsafe { SendInput(&events, size_of::<INPUT>() as i32) };
}

pub fn open_task_view() {
    press(&[VK_LWIN, VK_TAB]);
}

pub fn send(key: TaskViewKey) {
    press(&[match key {
        TaskViewKey::Left => VK_LEFT,
        TaskViewKey::Right => VK_RIGHT,
        TaskViewKey::Up => VK_UP,
        TaskViewKey::Down => VK_DOWN,
        TaskViewKey::Enter => VK_RETURN,
        TaskViewKey::Escape => VK_ESCAPE,
    }]);
}
