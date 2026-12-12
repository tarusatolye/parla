use super::{DisplayInfo, DisplayMode};

pub fn enumerate_displays() -> Vec<DisplayInfo> {
    vec![DisplayInfo {
        id: "DISPLAY1".to_string(),
        name: "Ana Ekran".to_string(),
        builtin: false,
        mode: DisplayMode::Software,
        brightness: 80,
        contrast: 50,
        temperature: 6500,
    }]
}

pub fn apply_display_values(
    _device_id: &str,
    _brightness: i32,
    _contrast: i32,
    _temperature: i32,
    _use_hw_ddc: bool,
) {
}

pub fn restore_all() {}
pub fn foreground_app() -> Option<String> {
    None
}
pub fn is_on_battery() -> Option<bool> {
    None
}
pub fn local_hhmm() -> String {
    "12:00".to_string()
}
