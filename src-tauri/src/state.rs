use serde::{Deserialize, Serialize};
use std::fs;
use std::path::PathBuf;

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct DisplayProfileConfig {
    pub device_id: String,
    pub custom_name: String,
    pub enabled: bool,
    pub use_hardware_ddc_ci: bool,
    pub brightness: i32,
    pub contrast: i32,
    pub temperature: i32,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct PresetItem {
    pub id: String,
    pub built_in_key: String,
    pub name: String,
    pub target_display: String, // "__ALL__" or device_id
    pub apply_brightness: bool,
    pub brightness: i32,
    pub apply_contrast: bool,
    pub contrast: i32,
    pub apply_temperature: bool,
    pub temperature: i32,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ScheduleItem {
    pub id: String,
    pub enabled: bool,
    pub time_hhmm: String, // "21:30"
    pub preset_id: String,
    pub target_display: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppRuleItem {
    pub id: String,
    pub enabled: bool,
    pub process_name: String,
    pub preset_id: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct TriggerRuleItem {
    pub id: String,
    pub enabled: bool,
    pub kind: String, // "on_battery", "on_ac"
    pub preset_id: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct HotkeyBinding {
    pub action: String, // "BrightUp", "BrightDown", "WarmToggle", "CyclePresets", "ToggleFlyout"
    pub shortcut: String,
    pub enabled: bool,
    pub step: i32,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ParlaSettings {
    pub language: String,
    pub theme: String,
    pub start_at_login: bool,
    pub start_in_tray: bool,
    pub show_tray_icon: bool,
    pub minimize_to_tray: bool,
    pub auto_hide_flyout: bool,
    pub show_briefly_on_level_change: bool,
    pub reapply_on_startup: bool,
    pub restore_on_exit: bool,
    pub keep_display_offsets: bool,
    pub enable_schedules: bool,
    pub enable_app_rules: bool,
    pub enable_triggers: bool,
    pub enable_hotkeys: bool,
    pub flyout_opacity: i32,
    pub tray_scroll_step: i32,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ParlaConfig {
    pub settings: ParlaSettings,
    pub active_preset_id: String,
    pub displays: Vec<DisplayProfileConfig>,
    pub presets: Vec<PresetItem>,
    pub schedules: Vec<ScheduleItem>,
    pub app_rules: Vec<AppRuleItem>,
    pub triggers: Vec<TriggerRuleItem>,
    pub hotkeys: Vec<HotkeyBinding>,
}

pub fn default_presets() -> Vec<PresetItem> {
    vec![
        PresetItem {
            id: "daylight".to_string(),
            built_in_key: "daylight".to_string(),
            name: "Gün Işığı".to_string(),
            target_display: "__ALL__".to_string(),
            apply_brightness: true,
            brightness: 90,
            apply_contrast: true,
            contrast: 50,
            apply_temperature: true,
            temperature: 6500,
        },
        PresetItem {
            id: "work".to_string(),
            built_in_key: "work".to_string(),
            name: "Çalışma".to_string(),
            target_display: "__ALL__".to_string(),
            apply_brightness: true,
            brightness: 70,
            apply_contrast: true,
            contrast: 50,
            apply_temperature: true,
            temperature: 5200,
        },
        PresetItem {
            id: "movie".to_string(),
            built_in_key: "movie".to_string(),
            name: "Film Gecesi".to_string(),
            target_display: "__ALL__".to_string(),
            apply_brightness: true,
            brightness: 35,
            apply_contrast: true,
            contrast: 55,
            apply_temperature: true,
            temperature: 3600,
        },
        PresetItem {
            id: "night".to_string(),
            built_in_key: "night".to_string(),
            name: "Gece Okuma".to_string(),
            target_display: "__ALL__".to_string(),
            apply_brightness: true,
            brightness: 25,
            apply_contrast: true,
            contrast: 48,
            apply_temperature: true,
            temperature: 2700,
        },
    ]
}

pub fn default_hotkeys() -> Vec<HotkeyBinding> {
    vec![
        HotkeyBinding {
            action: "BrightUp".to_string(),
            shortcut: "CommandOrControl+Shift+Up".to_string(),
            enabled: false,
            step: 5,
        },
        HotkeyBinding {
            action: "BrightDown".to_string(),
            shortcut: "CommandOrControl+Shift+Down".to_string(),
            enabled: false,
            step: 5,
        },
        HotkeyBinding {
            action: "CyclePresets".to_string(),
            shortcut: "CommandOrControl+Shift+P".to_string(),
            enabled: false,
            step: 0,
        },
        HotkeyBinding {
            action: "ToggleFlyout".to_string(),
            shortcut: "CommandOrControl+Shift+B".to_string(),
            enabled: false,
            step: 0,
        },
    ]
}

pub fn default_config() -> ParlaConfig {
    ParlaConfig {
        settings: ParlaSettings {
            language: "tr".to_string(),
            theme: "dark".to_string(),
            start_at_login: false,
            start_in_tray: true,
            show_tray_icon: true,
            minimize_to_tray: true,
            auto_hide_flyout: true,
            show_briefly_on_level_change: true,
            reapply_on_startup: true,
            restore_on_exit: false,
            keep_display_offsets: false,
            enable_schedules: true,
            enable_app_rules: true,
            enable_triggers: true,
            enable_hotkeys: false,
            flyout_opacity: 96,
            tray_scroll_step: 5,
        },
        active_preset_id: "".to_string(),
        displays: Vec::new(),
        presets: default_presets(),
        schedules: vec![ScheduleItem {
            id: "sched_night".to_string(),
            enabled: false,
            time_hhmm: "21:30".to_string(),
            preset_id: "night".to_string(),
            target_display: "__ALL__".to_string(),
        }],
        app_rules: Vec::new(),
        triggers: vec![
            TriggerRuleItem {
                id: "trig_battery".to_string(),
                enabled: false,
                kind: "on_battery".to_string(),
                preset_id: "work".to_string(),
            },
            TriggerRuleItem {
                id: "trig_ac".to_string(),
                enabled: false,
                kind: "on_ac".to_string(),
                preset_id: "daylight".to_string(),
            },
        ],
        hotkeys: default_hotkeys(),
    }
}

pub fn config_path() -> PathBuf {
    #[cfg(target_os = "windows")]
    {
        if let Ok(appdata) = std::env::var("APPDATA") {
            return PathBuf::from(appdata).join("Parla").join("config.json");
        }
    }
    #[cfg(target_os = "macos")]
    {
        if let Ok(home) = std::env::var("HOME") {
            return PathBuf::from(home)
                .join("Library")
                .join("Application Support")
                .join("Parla")
                .join("config.json");
        }
    }
    PathBuf::from("parla-config.json")
}

pub fn load_config() -> ParlaConfig {
    let path = config_path();
    let def = default_config();
    if let Ok(raw) = fs::read_to_string(&path) {
        if let Ok(mut parsed) = serde_json::from_str::<ParlaConfig>(&raw) {
            if parsed.presets.is_empty() {
                parsed.presets = def.presets;
            }
            if parsed.hotkeys.is_empty() {
                parsed.hotkeys = def.hotkeys;
            }
            parsed.settings.tray_scroll_step = parsed.settings.tray_scroll_step.clamp(1, 20);
            parsed.settings.flyout_opacity = parsed.settings.flyout_opacity.clamp(50, 100);
            return parsed;
        }
    }
    def
}

pub fn save_config(cfg: &ParlaConfig) {
    let path = config_path();
    if let Some(parent) = path.parent() {
        let _ = fs::create_dir_all(parent);
    }
    if let Ok(raw) = serde_json::to_string_pretty(cfg) {
        let _ = fs::write(path, raw);
    }
}

pub fn apply_startup(enabled: bool) {
    #[cfg(target_os = "macos")]
    {
        let Ok(home) = std::env::var("HOME") else { return };
        let dir = PathBuf::from(home).join("Library").join("LaunchAgents");
        let plist = dir.join("tr.tarus.parla.plist");
        if enabled {
            let Ok(exe) = std::env::current_exe() else { return };
            let _ = fs::create_dir_all(&dir);
            let body = format!(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n\
                 <!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n\
                 <plist version=\"1.0\">\n<dict>\n\
                 \t<key>Label</key><string>tr.tarus.parla</string>\n\
                 \t<key>ProgramArguments</key><array><string>{}</string></array>\n\
                 \t<key>RunAtLoad</key><true/>\n\
                 </dict>\n</plist>\n",
                exe.display()
            );
            let _ = fs::write(plist, body);
        } else {
            let _ = fs::remove_file(plist);
        }
    }
    #[cfg(not(target_os = "macos"))]
    {
        let _ = enabled;
    }
}
