//! Console Mode's rules, with no UI and no Windows calls: settings, screens, sound, the session and
//! its recovery, launchers, controllers and TVs. `cm-platform` connects them to Windows, `cm-app` to
//! the interface.

pub mod logging;

pub mod config;
pub mod storage;

pub mod audio;
pub mod borrowed;
pub mod desktop;
pub mod desktop_icons;
pub mod display;
pub mod display_trial;
pub mod game_screen;
pub mod journal;
pub mod pointer;
pub mod waiting;

pub mod games;
pub mod launcher;
pub mod launcher_pointer;
pub mod mode_cache;
pub mod rdr2;
pub mod steam;
pub mod windows_list;

pub mod controller_battery;
pub mod controller_connect;
pub mod controller_mouse;
pub mod controller_wake;
pub mod hid_usage;
pub mod pads;
pub mod shortcuts;
pub mod task_view_keys;

pub mod desk;
pub mod engine;
pub mod session;

pub mod boot_intro;
pub mod control;
pub mod diagnostics;
pub mod helper_apps;
pub mod release_notes;
pub mod rtss_overlay;
pub mod samsung;
pub mod session_menu_tour;
pub mod tv;
pub mod update;
