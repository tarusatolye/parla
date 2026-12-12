export type ThemeId = "system" | "dark" | "light";
export type LanguageId = "tr" | "en";

export interface DisplayInfo {
  id: string;
  name: string;
  builtin: boolean;
  mode: "builtin" | "ddc" | "software";
  brightness: number;
  contrast: number;
  temperature: number;
}

export interface DisplayProfileConfig {
  deviceId: string;
  customName: string;
  enabled: boolean;
  useHardwareDdcCi: boolean;
  brightness: number;
  contrast: number;
  temperature: number;
}

export interface PresetItem {
  id: string;
  builtInKey: string;
  name: string;
  targetDisplay: string;
  applyBrightness: boolean;
  brightness: number;
  applyContrast: boolean;
  contrast: number;
  applyTemperature: boolean;
  temperature: number;
}

export interface ScheduleItem {
  id: string;
  enabled: boolean;
  timeHhmm: string;
  presetId: string;
  targetDisplay: string;
}

export interface AppRuleItem {
  id: string;
  enabled: boolean;
  processName: string;
  presetId: string;
}

export interface TriggerRuleItem {
  id: string;
  enabled: boolean;
  kind: "on_battery" | "on_ac";
  presetId: string;
}

export interface HotkeyBinding {
  action: string;
  shortcut: string;
  enabled: boolean;
  step: number;
}

export interface ParlaSettings {
  language: LanguageId;
  theme: ThemeId;
  startAtLogin: boolean;
  startInTray: boolean;
  showTrayIcon: boolean;
  minimizeToTray: boolean;
  autoHideFlyout: boolean;
  showBrieflyOnLevelChange: boolean;
  reapplyOnStartup: boolean;
  restoreOnExit: boolean;
  keepDisplayOffsets: boolean;
  enableSchedules: boolean;
  enableAppRules: boolean;
  enableTriggers: boolean;
  enableHotkeys: boolean;
  flyoutOpacity: number;
  trayScrollStep: number;
}

export interface ParlaConfig {
  settings: ParlaSettings;
  activePresetId: string;
  displays: DisplayProfileConfig[];
  presets: PresetItem[];
  schedules: ScheduleItem[];
  appRules: AppRuleItem[];
  triggers: TriggerRuleItem[];
  hotkeys: HotkeyBinding[];
}
