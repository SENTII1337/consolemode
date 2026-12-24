//! What Windows says about a screen, read the way it is meant.

use cm_core::game_screen::Hdr;

#[test]
fn automatic_color_management_is_not_hdr() {
    let (supported, enabled, wide_color) = (1, 2, 4);
    assert_eq!(Hdr::from_color_flags(0), Hdr::Unsupported);
    assert_eq!(Hdr::from_color_flags(supported), Hdr::Off);
    assert_eq!(Hdr::from_color_flags(supported | enabled), Hdr::On);
    assert_eq!(Hdr::from_color_flags(supported | enabled | wide_color), Hdr::Off);
}

#[test]
fn windows_11_24h2_names_hdr_itself() {
    let (advanced, active, hdr, hdr_on, wide, wide_on) = (1, 2, 1 << 4, 1 << 5, 1 << 6, 1 << 7);
    // a screen with accurate colors only
    assert_eq!(Hdr::from_color_flags_2(advanced | active | wide | wide_on), Hdr::Unsupported);
    assert_eq!(Hdr::from_color_flags_2(advanced | hdr), Hdr::Off);
    assert_eq!(Hdr::from_color_flags_2(advanced | active | hdr | wide | wide_on), Hdr::Off);
    assert_eq!(Hdr::from_color_flags_2(advanced | active | hdr | hdr_on), Hdr::On);
}
