#[cfg_attr(not(target_os = "macos"), allow(dead_code))]
mod color;
mod display;
mod state;
#[cfg(target_os = "macos")]
mod tray_scroll_macos;

use crate::display::DisplayInfo;
use crate::state::{
    apply_startup, load_config, save_config, AppRuleItem, DisplayProfileConfig, HotkeyBinding,
    ParlaConfig, ParlaSettings, PresetItem, ScheduleItem, TriggerRuleItem,
};
use std::process::Command;
use std::sync::Mutex;
use std::time::Duration;
use tauri::menu::{Menu, MenuItem, PredefinedMenuItem};
use tauri::tray::{MouseButton, TrayIconBuilder, TrayIconEvent};
use tauri::{AppHandle, Emitter, Manager, PhysicalPosition, Position, State};

pub struct AppState(pub Mutex<ParlaConfig>);

#[tauri::command]
fn get_config(state: State<AppState>) -> ParlaConfig {
    state.0.lock().unwrap().clone()
}

#[tauri::command]
fn get_displays(state: State<AppState>) -> Vec<DisplayInfo> {
    let mut cfg = state.0.lock().unwrap();
    let mut list = display::enumerate_displays();
    for d in &mut list {
        if let Some(p) = cfg.displays.iter().find(|p| p.device_id == d.id) {
            d.brightness = p.brightness;
            d.contrast = p.contrast;
            d.temperature = p.temperature;
        } else {
            cfg.displays.push(DisplayProfileConfig {
                device_id: d.id.clone(),
                custom_name: String::new(),
                enabled: true,
                use_hardware_ddc_ci: true,
                brightness: d.brightness,
                contrast: d.contrast,
                temperature: d.temperature,
            });
        }
    }
    save_config(&cfg);
    list
}

#[tauri::command]
fn set_display_values(
    app: AppHandle,
    state: State<AppState>,
    device_id: String,
    brightness: i32,
    contrast: i32,
    temperature: i32,
) {
    let b = brightness.clamp(0, 100);
    let c = contrast.clamp(0, 100);
    let t = temperature.clamp(1800, 6500);
    let use_hw = {
        let mut cfg = state.0.lock().unwrap();
        if let Some(p) = cfg.displays.iter_mut().find(|p| p.device_id == device_id) {
            p.brightness = b;
            p.contrast = c;
            p.temperature = t;
            let hw = p.use_hardware_ddc_ci;
            save_config(&cfg);
            hw
        } else {
            cfg.displays.push(DisplayProfileConfig {
                device_id: device_id.clone(),
                custom_name: String::new(),
                enabled: true,
                use_hardware_ddc_ci: true,
                brightness: b,
                contrast: c,
                temperature: t,
            });
            save_config(&cfg);
            true
        }
    };
    display::apply_display_values(&device_id, b, c, t, use_hw);
    let _ = app.emit("parla-displays-changed", ());
}

fn apply_preset_internal(app: &AppHandle, preset: &PresetItem) {
    let targets: Vec<(String, i32, i32, i32, bool)> = {
        let st = app.state::<AppState>();
        let mut cfg = st.0.lock().unwrap();
        cfg.active_preset_id = preset.id.clone();
        let mut out = Vec::new();
        for p in &mut cfg.displays {
            if preset.target_display == "__ALL__" || preset.target_display == p.device_id {
                if preset.apply_brightness {
                    p.brightness = preset.brightness.clamp(0, 100);
                }
                if preset.apply_contrast {
                    p.contrast = preset.contrast.clamp(0, 100);
                }
                if preset.apply_temperature {
                    p.temperature = preset.temperature.clamp(1800, 6500);
                }
                out.push((
                    p.device_id.clone(),
                    p.brightness,
                    p.contrast,
                    p.temperature,
                    p.use_hardware_ddc_ci,
                ));
            }
        }
        save_config(&cfg);
        out
    };
    for (id, b, c, t, hw) in targets {
        display::apply_display_values(&id, b, c, t, hw);
    }
    let _ = app.emit("parla-displays-changed", ());
}

#[tauri::command]
fn apply_preset(app: AppHandle, state: State<AppState>, preset_id: String) -> Result<(), String> {
    let preset = {
        let cfg = state.0.lock().unwrap();
        cfg.presets.iter().find(|p| p.id == preset_id).cloned()
    };
    let Some(p) = preset else {
        return Err("Ön ayar bulunamadı".to_string());
    };
    apply_preset_internal(&app, &p);
    Ok(())
}

#[tauri::command]
fn update_settings(state: State<AppState>, settings: ParlaSettings) -> ParlaSettings {
    let mut cfg = state.0.lock().unwrap();
    let prev = cfg.settings.start_at_login;
    cfg.settings = settings;
    cfg.settings.tray_scroll_step = cfg.settings.tray_scroll_step.clamp(1, 20);
    cfg.settings.flyout_opacity = cfg.settings.flyout_opacity.clamp(50, 100);
    if cfg.settings.start_at_login != prev {
        apply_startup(cfg.settings.start_at_login);
    }
    save_config(&cfg);
    cfg.settings.clone()
}

#[tauri::command]
fn update_presets(state: State<AppState>, presets: Vec<PresetItem>) -> Vec<PresetItem> {
    let mut cfg = state.0.lock().unwrap();
    cfg.presets = presets;
    save_config(&cfg);
    cfg.presets.clone()
}

#[tauri::command]
fn update_schedules(state: State<AppState>, schedules: Vec<ScheduleItem>) -> Vec<ScheduleItem> {
    let mut cfg = state.0.lock().unwrap();
    cfg.schedules = schedules;
    save_config(&cfg);
    cfg.schedules.clone()
}

#[tauri::command]
fn update_app_rules(state: State<AppState>, rules: Vec<AppRuleItem>) -> Vec<AppRuleItem> {
    let mut cfg = state.0.lock().unwrap();
    cfg.app_rules = rules;
    save_config(&cfg);
    cfg.app_rules.clone()
}

#[tauri::command]
fn update_triggers(state: State<AppState>, triggers: Vec<TriggerRuleItem>) -> Vec<TriggerRuleItem> {
    let mut cfg = state.0.lock().unwrap();
    cfg.triggers = triggers;
    save_config(&cfg);
    cfg.triggers.clone()
}

#[tauri::command]
fn update_hotkeys(state: State<AppState>, hotkeys: Vec<HotkeyBinding>) -> Vec<HotkeyBinding> {
    let mut cfg = state.0.lock().unwrap();
    cfg.hotkeys = hotkeys;
    save_config(&cfg);
    cfg.hotkeys.clone()
}

#[tauri::command]
fn open_main_window(app: AppHandle) {
    if let Some(w) = app.get_webview_window("main") {
        let _ = w.unminimize();
        let _ = w.show();
        let _ = w.set_focus();
    }
}

#[tauri::command]
fn hide_flyout(app: AppHandle) {
    if let Some(w) = app.get_webview_window("flyout") {
        let _ = w.hide();
    }
}

#[tauri::command]
fn open_calibration_screen(app: AppHandle) {
    if let Some(w) = app.get_webview_window("calibration") {
        let _ = w.show();
        let _ = w.set_focus();
    }
}

#[tauri::command]
fn close_calibration_screen(app: AppHandle) {
    if let Some(w) = app.get_webview_window("calibration") {
        let _ = w.hide();
    }
}

#[tauri::command]
fn open_system_display_settings() {
    #[cfg(target_os = "macos")]
    {
        let _ = Command::new("open")
            .arg("x-apple.systempreferences:com.apple.Displays-Settings.extension")
            .spawn();
    }
    #[cfg(target_os = "windows")]
    {
        let _ = Command::new("cmd")
            .args(["/c", "start", "ms-settings:display"])
            .spawn();
    }
}

fn position_flyout_near_tray(app: &AppHandle, w: &tauri::WebviewWindow) {
    let Some(tray) = app.tray_by_id("main") else {
        return;
    };
    let Ok(Some(rect)) = tray.rect() else {
        return;
    };
    let scale = app
        .primary_monitor()
        .ok()
        .flatten()
        .map(|m| m.scale_factor())
        .unwrap_or(1.0);
    let win_w = 360.0 * scale;
    let win_h = 470.0 * scale;

    let (rx, ry) = match rect.position {
        Position::Physical(p) => (p.x as f64, p.y as f64),
        Position::Logical(p) => (p.x * scale, p.y * scale),
    };
    let (rw, _rh) = match rect.size {
        tauri::Size::Physical(s) => (s.width as f64, s.height as f64),
        tauri::Size::Logical(s) => (s.width * scale, s.height * scale),
    };

    let mut x = rx + (rw / 2.0) - (win_w / 2.0);
    #[cfg(target_os = "macos")]
    let y = ry + _rh + (6.0 * scale);
    #[cfg(not(target_os = "macos"))]
    let y = (ry - win_h - (8.0 * scale)).max(12.0 * scale);

    if let Ok(Some(mon)) = app.primary_monitor() {
        let max_x = (mon.size().width as f64) - win_w - (12.0 * scale);
        x = x.clamp(12.0 * scale, max_x.max(12.0 * scale));
    }

    let _ = w.set_position(PhysicalPosition::new(x.round() as i32, y.round() as i32));
}

pub fn toggle_flyout_window(app: &AppHandle) {
    if let Some(w) = app.get_webview_window("flyout") {
        let visible = w.is_visible().unwrap_or(false);
        if visible {
            let _ = w.hide();
        } else {
            position_flyout_near_tray(app, &w);
            let _ = w.show();
            let _ = w.set_focus();
        }
    }
}

pub fn tray_step_brightness(app: &AppHandle, ticks: i32) {
    if ticks == 0 {
        return;
    }
    let (step, show_osd, targets) = {
        let st = app.state::<AppState>();
        let mut cfg = st.0.lock().unwrap();
        let step = cfg.settings.tray_scroll_step.clamp(1, 20);
        let osd = cfg.settings.show_briefly_on_level_change;
        if cfg.displays.is_empty() {
            for d in display::enumerate_displays() {
                cfg.displays.push(DisplayProfileConfig {
                    device_id: d.id,
                    custom_name: String::new(),
                    enabled: true,
                    use_hardware_ddc_ci: true,
                    brightness: d.brightness,
                    contrast: d.contrast,
                    temperature: d.temperature,
                });
            }
        }
        let mut out = Vec::new();
        for p in &mut cfg.displays {
            if !p.enabled {
                continue;
            }
            p.brightness = (p.brightness + (ticks * step)).clamp(0, 100);
            out.push((
                p.device_id.clone(),
                p.brightness,
                p.contrast,
                p.temperature,
                p.use_hardware_ddc_ci,
            ));
        }
        save_config(&cfg);
        (step, osd, out)
    };

    let _ = step;
    let mut avg_b = 0;
    for (id, b, c, t, hw) in &targets {
        display::apply_display_values(id, *b, *c, *t, *hw);
        avg_b = *b;
    }
    let _ = app.emit("parla-displays-changed", ());
    if show_osd && !targets.is_empty() {
        let _ = app.emit(
            "parla-osd",
            serde_json::json!({ "brightness": avg_b }),
        );
        if let Some(osd) = app.get_webview_window("osd") {
            let _ = osd.show();
            let osd_clone = osd.clone();
            std::thread::spawn(move || {
                std::thread::sleep(Duration::from_millis(1400));
                let _ = osd_clone.hide();
            });
        }
    }
}

pub fn probe_cli() {
    let displays = display::enumerate_displays();
    println!(
        "Parla v{} | Displays={}",
        env!("CARGO_PKG_VERSION"),
        displays.len()
    );
    for d in &displays {
        println!(
            " - {} [{}] Builtin={} Mode={:?} Brightness={}% Contrast={}% Temp={}K",
            d.name, d.id, d.builtin, d.mode, d.brightness, d.contrast, d.temperature
        );
    }
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let initial = load_config();
    let start_in_tray = initial.settings.start_in_tray;
    let reapply = initial.settings.reapply_on_startup;

    tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            open_main_window(app.clone());
        }))
        .plugin(tauri_plugin_global_shortcut::Builder::new().build())
        .plugin(tauri_plugin_process::init())
        .manage(AppState(Mutex::new(initial)))
        .setup(move |app| {
            let open_flyout_item =
                MenuItem::with_id(app, "open_flyout", "Parla'yı Aç", true, None::<&str>)?;
            let open_settings_item =
                MenuItem::with_id(app, "open_settings", "Parla Ayarları", true, None::<&str>)?;
            let quit_item =
                MenuItem::with_id(app, "quit", "Parla'dan Çık", true, None::<&str>)?;
            let sep = PredefinedMenuItem::separator(app)?;
            let sys_disp_item =
                MenuItem::with_id(app, "sys_display", "Sistem Ekran Ayarları", true, None::<&str>)?;

            let menu = Menu::with_items(
                app,
                &[
                    &open_flyout_item,
                    &open_settings_item,
                    &quit_item,
                    &sep,
                    &sys_disp_item,
                ],
            )?;

            let tray_bytes: &[u8] = include_bytes!("../icons/tray-white.png");
            let mut tray_builder = TrayIconBuilder::with_id("main")
                .menu(&menu)
                .show_menu_on_left_click(false)
                .tooltip("Parla · Ekran Parlaklığı & Renk Sıcaklığı");
            if let Ok(img) = tauri::image::Image::from_bytes(tray_bytes) {
                tray_builder = tray_builder.icon(img);
                #[cfg(target_os = "macos")]
                {
                    tray_builder = tray_builder.icon_as_template(true);
                }
            } else if let Some(icon) = app.default_window_icon() {
                tray_builder = tray_builder.icon(icon.clone());
            }

            tray_builder
                .on_menu_event(|app, event| match event.id.as_ref() {
                    "open_flyout" => toggle_flyout_window(app),
                    "open_settings" => open_main_window(app.clone()),
                    "quit" => {
                        let restore = app
                            .state::<AppState>()
                            .0
                            .lock()
                            .map(|c| c.settings.restore_on_exit)
                            .unwrap_or(false);
                        if restore {
                            display::restore_all();
                        }
                        app.exit(0);
                    }
                    "sys_display" => open_system_display_settings(),
                    _ => {}
                })
                .on_tray_icon_event(|tray, event| {
                    if let TrayIconEvent::Click {
                        button: MouseButton::Left,
                        ..
                    } = event
                    {
                        toggle_flyout_window(tray.app_handle());
                    }
                })
                .build(app)?;

            #[cfg(target_os = "macos")]
            {
                tray_scroll_macos::baslat(app.handle().clone());
            }

            if reapply {
                let list = {
                    let st = app.state::<AppState>();
                    let cfg = st.0.lock().unwrap();
                    cfg.displays.clone()
                };
                for p in list {
                    if p.enabled {
                        display::apply_display_values(
                            &p.device_id,
                            p.brightness,
                            p.contrast,
                            p.temperature,
                            p.use_hardware_ddc_ci,
                        );
                    }
                }
            }

            if !start_in_tray {
                open_main_window(app.handle().clone());
            }

            // Automation loop: Schedules + App Rules + Power Triggers
            let app_bg = app.handle().clone();
            std::thread::spawn(move || {
                let mut last_hhmm = String::new();
                let mut last_app = String::new();
                let mut last_batt: Option<bool> = None;
                loop {
                    std::thread::sleep(Duration::from_millis(2000));
                    let cfg = app_bg.state::<AppState>().0.lock().unwrap().clone();

                    if cfg.settings.enable_schedules {
                        let hhmm = display::local_hhmm();
                        if hhmm != last_hhmm {
                            last_hhmm = hhmm.clone();
                            if let Some(sc) = cfg
                                .schedules
                                .iter()
                                .find(|s| s.enabled && s.time_hhmm.trim() == hhmm)
                            {
                                if let Some(preset) = cfg.presets.iter().find(|p| p.id == sc.preset_id) {
                                    apply_preset_internal(&app_bg, preset);
                                }
                            }
                        }
                    }

                    if cfg.settings.enable_app_rules && !cfg.app_rules.is_empty() {
                        if let Some(front) = display::foreground_app() {
                            let fl = front.to_lowercase();
                            if fl != last_app {
                                last_app = fl.clone();
                                if let Some(rule) = cfg.app_rules.iter().find(|r| {
                                    r.enabled
                                        && !r.process_name.trim().is_empty()
                                        && fl.contains(&r.process_name.trim().to_lowercase())
                                }) {
                                    if let Some(preset) =
                                        cfg.presets.iter().find(|p| p.id == rule.preset_id)
                                    {
                                        apply_preset_internal(&app_bg, preset);
                                    }
                                }
                            }
                        }
                    }

                    if cfg.settings.enable_triggers && !cfg.triggers.is_empty() {
                        if let Some(on_batt) = display::is_on_battery() {
                            if last_batt.is_some() && last_batt != Some(on_batt) {
                                let kind = if on_batt { "on_battery" } else { "on_ac" };
                                if let Some(tr) = cfg.triggers.iter().find(|t| t.enabled && t.kind == kind) {
                                    if let Some(preset) =
                                        cfg.presets.iter().find(|p| p.id == tr.preset_id)
                                    {
                                        apply_preset_internal(&app_bg, preset);
                                    }
                                }
                            }
                            last_batt = Some(on_batt);
                        }
                    }
                }
            });

            Ok(())
        })
        .on_window_event(|window, event| match event {
            tauri::WindowEvent::CloseRequested { api, .. } => {
                if window.label() == "main" {
                    let to_tray = window
                        .state::<AppState>()
                        .0
                        .lock()
                        .map(|c| c.settings.minimize_to_tray)
                        .unwrap_or(true);
                    if to_tray {
                        api.prevent_close();
                        let _ = window.hide();
                    }
                } else if window.label() == "flyout" || window.label() == "calibration" {
                    api.prevent_close();
                    let _ = window.hide();
                }
            }
            tauri::WindowEvent::Focused(false) => {
                if window.label() == "flyout" {
                    let auto_hide = window
                        .state::<AppState>()
                        .0
                        .lock()
                        .map(|c| c.settings.auto_hide_flyout)
                        .unwrap_or(true);
                    if auto_hide {
                        let _ = window.hide();
                    }
                }
            }
            _ => {}
        })
        .invoke_handler(tauri::generate_handler![
            get_config,
            get_displays,
            set_display_values,
            apply_preset,
            update_settings,
            update_presets,
            update_schedules,
            update_app_rules,
            update_triggers,
            update_hotkeys,
            open_main_window,
            hide_flyout,
            open_calibration_screen,
            close_calibration_screen,
            open_system_display_settings
        ])
        .run(tauri::generate_context!())
        .expect("error while running parla application");
}
