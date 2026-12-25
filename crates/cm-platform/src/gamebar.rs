//! Windows' own "open Game Bar with the controller button". A short press of that button can only be used
//! as a shortcut while Game Bar leaves it alone.

use crate::registry;

const KEY: &str = r"Software\Microsoft\GameBar";
const VALUE: &str = "UseNexusForGameBarEnabled";

/// Windows treats a missing value as on.
fn takes_guide_button() -> bool {
    registry::user::<u32>(KEY, VALUE) != Some(0)
}

pub fn set_takes_guide_button(on: bool) -> std::io::Result<()> {
    if takes_guide_button() == on {
        return Ok(());
    }
    registry::set_user(KEY, VALUE, &u32::from(on))?;
    cm_core::log!("Game Bar: o botão do controle {} a Game Bar", if on { "abre" } else { "não abre" });
    Ok(())
}
