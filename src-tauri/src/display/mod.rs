use serde::{Deserialize, Serialize};

#[cfg(target_os = "macos")]
mod macos;
#[cfg(target_os = "windows")]
mod windows;

#[derive(Debug, Clone, Serialize, Deserialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub enum DisplayMode {
    Builtin,
    Ddc,
    Software,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct DisplayInfo {
    pub id: String,
    pub name: String,
    pub builtin: bool,
    pub mode: DisplayMode,
    pub brightness: i32,
    pub contrast: i32,
    pub temperature: i32,
}

pub fn enumerate_displays() -> Vec<DisplayInfo> {
    #[cfg(target_os = "macos")]
    {
        return macos::enumerate_displays();
    }
    #[cfg(target_os = "windows")]
    {
        return windows::enumerate_displays();
    }
    #[allow(unreachable_code)]
    Vec::new()
}

pub fn apply_display_values(
    device_id: &str,
    brightness: i32,
    contrast: i32,
    temperature: i32,
    use_hw_ddc: bool,
) {
    #[cfg(target_os = "macos")]
    macos::apply_display_values(device_id, brightness, contrast, temperature, use_hw_ddc);
    #[cfg(target_os = "windows")]
    windows::apply_display_values(device_id, brightness, contrast, temperature, use_hw_ddc);
}

pub fn restore_all() {
    #[cfg(target_os = "macos")]
    macos::restore_all();
    #[cfg(target_os = "windows")]
    windows::restore_all();
}

pub fn foreground_app() -> Option<String> {
    #[cfg(target_os = "macos")]
    {
        return macos::foreground_app();
    }
    #[cfg(target_os = "windows")]
    {
        return windows::foreground_app();
    }
    #[allow(unreachable_code)]
    None
}

pub fn is_on_battery() -> Option<bool> {
    #[cfg(target_os = "macos")]
    {
        return macos::is_on_battery();
    }
    #[cfg(target_os = "windows")]
    {
        return windows::is_on_battery();
    }
    #[allow(unreachable_code)]
    None
}

pub fn local_hhmm() -> String {
    #[cfg(target_os = "macos")]
    {
        return macos::local_hhmm();
    }
    #[cfg(target_os = "windows")]
    {
        return windows::local_hhmm();
    }
    #[allow(unreachable_code)]
    "12:00".to_string()
}
