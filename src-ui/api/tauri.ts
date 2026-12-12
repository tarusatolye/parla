import { invoke } from "@tauri-apps/api/core";
import type {
  AppRuleItem,
  DisplayInfo,
  HotkeyBinding,
  ParlaConfig,
  ParlaSettings,
  PresetItem,
  ScheduleItem,
  TriggerRuleItem
} from "../types/parla";

function isTauri(): boolean {
  return typeof window !== "undefined" && "__TAURI_INTERNALS__" in window;
}

export async function getConfig(): Promise<ParlaConfig> {
  if (!isTauri()) {
    throw new Error("Tauri runtime required");
  }
  return invoke<ParlaConfig>("get_config");
}

export async function getDisplays(): Promise<DisplayInfo[]> {
  if (!isTauri()) return [];
  return invoke<DisplayInfo[]>("get_displays");
}

export async function setDisplayValues(
  deviceId: string,
  brightness: number,
  contrast: number,
  temperature: number
): Promise<void> {
  if (!isTauri()) return;
  await invoke("set_display_values", { deviceId, brightness, contrast, temperature });
}

export async function applyPreset(presetId: string): Promise<void> {
  if (!isTauri()) return;
  await invoke("apply_preset", { presetId });
}

export async function updateSettings(settings: ParlaSettings): Promise<ParlaSettings> {
  if (!isTauri()) return settings;
  return invoke<ParlaSettings>("update_settings", { settings });
}

export async function updatePresets(presets: PresetItem[]): Promise<PresetItem[]> {
  if (!isTauri()) return presets;
  return invoke<PresetItem[]>("update_presets", { presets });
}

export async function updateSchedules(schedules: ScheduleItem[]): Promise<ScheduleItem[]> {
  if (!isTauri()) return schedules;
  return invoke<ScheduleItem[]>("update_schedules", { schedules });
}

export async function updateAppRules(rules: AppRuleItem[]): Promise<AppRuleItem[]> {
  if (!isTauri()) return rules;
  return invoke<AppRuleItem[]>("update_app_rules", { rules });
}

export async function updateTriggers(triggers: TriggerRuleItem[]): Promise<TriggerRuleItem[]> {
  if (!isTauri()) return triggers;
  return invoke<TriggerRuleItem[]>("update_triggers", { triggers });
}

export async function updateHotkeys(hotkeys: HotkeyBinding[]): Promise<HotkeyBinding[]> {
  if (!isTauri()) return hotkeys;
  return invoke<HotkeyBinding[]>("update_hotkeys", { hotkeys });
}

export async function openMainWindow(): Promise<void> {
  if (!isTauri()) return;
  await invoke("open_main_window");
}

export async function hideFlyout(): Promise<void> {
  if (!isTauri()) return;
  await invoke("hide_flyout");
}

export async function openCalibrationScreen(): Promise<void> {
  if (!isTauri()) return;
  await invoke("open_calibration_screen");
}

export async function closeCalibrationScreen(): Promise<void> {
  if (!isTauri()) return;
  await invoke("close_calibration_screen");
}
