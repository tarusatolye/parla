using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DisplayDimmer
{
    public class InputAliasItem
    {
        public uint Code { get; set; }
        public string CustomName { get; set; }
        public bool Enabled { get; set; }

        public InputAliasItem()
        {
            Code = 0x11;
            CustomName = "";
            Enabled = true;
        }
    }

    public class DisplayProfileConfig
    {
        public string DeviceName { get; set; }
        public string CustomName { get; set; }
        public bool Enabled { get; set; }
        public bool UseHardwareDdcCi { get; set; }
        public int SavedBrightness { get; set; }
        public int SavedContrast { get; set; }
        public int SavedTemperature { get; set; }
        public uint LastInputCode { get; set; }
        public uint PreviousInputCode { get; set; }
        public List<InputAliasItem> InputAliases { get; set; }

        public DisplayProfileConfig()
        {
            DeviceName = "";
            CustomName = "";
            Enabled = true;
            UseHardwareDdcCi = true;
            SavedBrightness = 80;
            SavedContrast = 50;
            SavedTemperature = 6500;
            LastInputCode = 0;
            PreviousInputCode = 0;
            InputAliases = new List<InputAliasItem>();
        }

        public InputAliasItem GetOrCreateInputAlias(uint code)
        {
            if (InputAliases == null) InputAliases = new List<InputAliasItem>();
            for (int i = 0; i < InputAliases.Count; i++)
            {
                if (InputAliases[i].Code == code) return InputAliases[i];
            }
            InputAliasItem item = new InputAliasItem { Code = code, CustomName = "", Enabled = true };
            InputAliases.Add(item);
            return item;
        }
    }

    public class PresetItem
    {
        public string Id { get; set; }
        public string BuiltInKey { get; set; } // "movie", "daylight", "work", "custom", or ""
        public string Name { get; set; }
        public string TargetDisplay { get; set; } // "__ALL__" or device name
        public bool ApplyBrightness { get; set; }
        public int Brightness { get; set; }
        public bool ApplyContrast { get; set; }
        public int Contrast { get; set; }
        public bool ApplyTemperature { get; set; }
        public int Temperature { get; set; }

        // Default values restored when clicking Reset for this mode
        public int DefaultBrightness { get; set; }
        public int DefaultContrast { get; set; }
        public int DefaultTemperature { get; set; }
        public bool DefaultApplyBrightness { get; set; }
        public bool DefaultApplyContrast { get; set; }
        public bool DefaultApplyTemperature { get; set; }

        public PresetItem()
        {
            Id = Guid.NewGuid().ToString("N");
            BuiltInKey = "";
            Name = "Ön Ayar";
            TargetDisplay = "__ALL__";
            ApplyBrightness = true;
            Brightness = 50;
            ApplyContrast = false;
            Contrast = 50;
            ApplyTemperature = false;
            Temperature = 6500;

            DefaultBrightness = 50;
            DefaultContrast = 50;
            DefaultTemperature = 6500;
            DefaultApplyBrightness = true;
            DefaultApplyContrast = false;
            DefaultApplyTemperature = false;
        }

        public void ResetToDefaults()
        {
            if (BuiltInKey == "movie")
            {
                DefaultBrightness = 25; DefaultContrast = 50; DefaultTemperature = 3600;
                DefaultApplyBrightness = true; DefaultApplyContrast = true; DefaultApplyTemperature = true;
            }
            else if (BuiltInKey == "daylight")
            {
                DefaultBrightness = 90; DefaultContrast = 50; DefaultTemperature = 6500;
                DefaultApplyBrightness = true; DefaultApplyContrast = true; DefaultApplyTemperature = true;
            }
            else if (BuiltInKey == "work")
            {
                DefaultBrightness = 70; DefaultContrast = 50; DefaultTemperature = 5600;
                DefaultApplyBrightness = true; DefaultApplyContrast = true; DefaultApplyTemperature = true;
            }
            else if (BuiltInKey == "custom")
            {
                DefaultBrightness = 80; DefaultContrast = 50; DefaultTemperature = 6500;
                DefaultApplyBrightness = true; DefaultApplyContrast = true; DefaultApplyTemperature = true;
            }

            Brightness = DefaultBrightness;
            Contrast = DefaultContrast;
            Temperature = DefaultTemperature;
            ApplyBrightness = DefaultApplyBrightness;
            ApplyContrast = DefaultApplyContrast;
            ApplyTemperature = DefaultApplyTemperature;
        }
    }

    public class ScheduleItem
    {
        public string Id { get; set; }
        public bool Enabled { get; set; }
        public string Time { get; set; } // "HH:mm"
        public string TargetDisplay { get; set; } // "__ALL__" or device name
        public bool ApplyBrightness { get; set; }
        public int Brightness { get; set; }
        public bool ApplyContrast { get; set; }
        public int Contrast { get; set; }
        public bool ApplyTemperature { get; set; }
        public int Temperature { get; set; }

        public ScheduleItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Enabled = true;
            Time = "21:00";
            TargetDisplay = "__ALL__";
            ApplyBrightness = true;
            Brightness = 35;
            ApplyContrast = false;
            Contrast = 50;
            ApplyTemperature = true;
            Temperature = 3800;
        }
    }

    public class AppRuleItem
    {
        public string Id { get; set; }
        public bool Enabled { get; set; }
        public string ProcessName { get; set; } // e.g. "vlc" or "vlc.exe"
        public string TargetDisplay { get; set; } // "__ALL__" or device name
        public bool ApplyBrightness { get; set; }
        public int Brightness { get; set; }
        public bool ApplyContrast { get; set; }
        public int Contrast { get; set; }
        public bool ApplyTemperature { get; set; }
        public int Temperature { get; set; }

        public AppRuleItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Enabled = true;
            ProcessName = "vlc.exe";
            TargetDisplay = "__ALL__";
            ApplyBrightness = true;
            Brightness = 90;
            ApplyContrast = false;
            Contrast = 50;
            ApplyTemperature = false;
            Temperature = 6500;
        }
    }

    public class TriggerSettings
    {
        public bool IdleEnabled { get; set; }
        public int IdleMinutes { get; set; }
        public int IdleBrightness { get; set; }

        public bool LockEnabled { get; set; }
        public int LockBrightness { get; set; }

        public bool LowBatteryEnabled { get; set; }
        public int LowBatteryThreshold { get; set; }
        public int LowBatteryBrightness { get; set; }

        public bool BatteryPowerEnabled { get; set; }
        public int BatteryPowerBrightness { get; set; }

        public TriggerSettings()
        {
            IdleEnabled = false;
            IdleMinutes = 5;
            IdleBrightness = 20;

            LockEnabled = false;
            LockBrightness = 15;

            LowBatteryEnabled = false;
            LowBatteryThreshold = 20;
            LowBatteryBrightness = 25;

            BatteryPowerEnabled = false;
            BatteryPowerBrightness = 55;
        }
    }

    public class HotkeyBinding
    {
        public string Id { get; set; }
        public bool Enabled { get; set; }
        public string InputType { get; set; } // "Key", "WheelUp", "WheelDown", "MiddleClick", "XButton1", "XButton2"
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public uint VirtualKey { get; set; }
        public string KeyName { get; set; }
        public string Action { get; set; } // BrightnessUp, BrightnessDown, ContrastUp, ContrastDown, TempWarmer, TempCooler, SetBrightnessPercent, CycleModes, SwitchDisplay, CycleInput, SetInput, PreviousInput, ResetLevels
        public int Step { get; set; }
        public uint InputCode { get; set; } // VCP 0x60 input source code for SetInput
        public string TargetDisplay { get; set; } // "__ALL__", "__SELECTED__", or device name

        public HotkeyBinding()
        {
            Id = Guid.NewGuid().ToString("N");
            Enabled = true;
            InputType = "Key";
            Ctrl = false;
            Alt = false;
            Shift = false;
            VirtualKey = 0;
            KeyName = "";
            Action = "BrightnessUp";
            Step = 10;
            InputCode = 0x11;
            TargetDisplay = "__ALL__";
        }

        public bool IsMouseBinding
        {
            get
            {
                return !string.IsNullOrEmpty(InputType) &&
                       !string.Equals(InputType, "Key", StringComparison.OrdinalIgnoreCase);
            }
        }

        public string GetShortcutDisplay()
        {
            if (!IsMouseBinding && VirtualKey == 0 && string.IsNullOrEmpty(KeyName))
            {
                return Strings.Get("HotkeyUnassigned");
            }

            List<string> parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");

            if (IsMouseBinding)
            {
                switch (InputType)
                {
                    case "WheelUp": parts.Add("Scroll Up"); break;
                    case "WheelDown": parts.Add("Scroll Down"); break;
                    case "MiddleClick": parts.Add("Mouse Middle"); break;
                    case "XButton1": parts.Add("Mouse 4"); break;
                    case "XButton2": parts.Add("Mouse 5"); break;
                    default: parts.Add(InputType); break;
                }
            }
            else
            {
                parts.Add(string.IsNullOrEmpty(KeyName) ? ("0x" + VirtualKey.ToString("X")) : KeyName);
            }
            return string.Join(" + ", parts.ToArray());
        }
    }

    public class AppSettings
    {
        // Localization & Appearance
        public string Language { get; set; } // "tr" or "en"
        public string ThemeMode { get; set; } // "system", "dark", "light"
        public double FlyoutOpacity { get; set; } // 0.85..1.0
        public string AccentColorHex { get; set; } // "#2F6FEB"
        public bool ShowModeBadge { get; set; }
        public string FlyoutStyle { get; set; } // "tarus" (default) or "windows"

        // App behavior
        public bool StartWithWindows { get; set; }
        public bool StartInTray { get; set; }
        public bool ShowTrayIcon { get; set; }
        public bool AutoHideFlyout { get; set; }
        public bool BrieflyShowOnLevelChange { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }
        public int TrayScrollStep { get; set; }

        // Brightness behavior
        public bool ReapplySavedBrightnessOnLaunch { get; set; }
        public bool RestoreHardwareBrightnessOnExit { get; set; }
        public bool KeepBrightnessDifferencesInGroup { get; set; }
        public bool ExtraSoftwareDimmingProtection { get; set; }
        public bool UseEnhancedSoftwareDimming { get; set; }
        public bool UseOverlayForTemperature { get; set; }

        // Flyout section visibility filters
        public bool ShowDisplaysInMainWindow { get; set; }
        public bool ShowBrightnessInMainWindow { get; set; }
        public bool ShowContrastInMainWindow { get; set; }
        public bool ShowTemperatureInMainWindow { get; set; }
        public bool ShowInputsInMainWindow { get; set; }
        public bool ShowPresetsInMainWindow { get; set; }
        public bool FlyoutSectionFiltersV1Applied { get; set; }
        public bool FlyoutSectionFiltersV2InputsApplied { get; set; }

        // Master automation toggles
        public bool EnableSchedules { get; set; }
        public bool EnableAppRules { get; set; }
        public bool EnableTriggers { get; set; }
        public bool EnableHotkeys { get; set; }

        // Selection state
        public string LastSelectedDevice { get; set; }
        public string ActivePresetId { get; set; }
        public bool DefaultHotkeysV2Applied { get; set; }
        public bool BuiltInModesSeeded { get; set; }

        // Collections
        public List<DisplayProfileConfig> DisplayProfiles { get; set; }
        public List<PresetItem> Presets { get; set; }
        public List<ScheduleItem> Schedules { get; set; }
        public List<AppRuleItem> AppRules { get; set; }
        public TriggerSettings Triggers { get; set; }
        public List<HotkeyBinding> Hotkeys { get; set; }

        public AppSettings()
        {
            Language = "tr";
            ThemeMode = "system";
            FlyoutOpacity = 0.96;
            AccentColorHex = ""; // Empty = use active theme's native accent color
            ShowModeBadge = true;
            FlyoutStyle = "tarus";

            StartWithWindows = false;
            StartInTray = true;
            ShowTrayIcon = true;
            AutoHideFlyout = true;
            BrieflyShowOnLevelChange = false;
            MinimizeToTrayOnClose = true;
            TrayScrollStep = 5;

            ReapplySavedBrightnessOnLaunch = true;
            RestoreHardwareBrightnessOnExit = false;
            KeepBrightnessDifferencesInGroup = false;
            ExtraSoftwareDimmingProtection = true;
            UseEnhancedSoftwareDimming = true;
            UseOverlayForTemperature = false;

            ShowDisplaysInMainWindow = true;
            ShowBrightnessInMainWindow = true;
            ShowContrastInMainWindow = true;
            ShowTemperatureInMainWindow = true;
            ShowInputsInMainWindow = true;
            ShowPresetsInMainWindow = true;
            FlyoutSectionFiltersV1Applied = true;
            FlyoutSectionFiltersV2InputsApplied = true;

            EnableSchedules = true;
            EnableAppRules = true;
            EnableTriggers = true;
            EnableHotkeys = true;

            LastSelectedDevice = "";
            ActivePresetId = "";

            DisplayProfiles = new List<DisplayProfileConfig>();
            Presets = new List<PresetItem>();
            Schedules = new List<ScheduleItem>();
            AppRules = new List<AppRuleItem>();
            Triggers = new TriggerSettings();
            Hotkeys = new List<HotkeyBinding>();
        }

        public void EnsureDefaults()
        {
            NormalizeCollections();
            if (TrayScrollStep < 1 || TrayScrollStep > 25) TrayScrollStep = 5;
            if (!FlyoutSectionFiltersV1Applied)
            {
                ShowDisplaysInMainWindow = true;
                ShowBrightnessInMainWindow = true;
                ShowContrastInMainWindow = true;
                ShowTemperatureInMainWindow = true;
                FlyoutSectionFiltersV1Applied = true;
            }
            if (!FlyoutSectionFiltersV2InputsApplied)
            {
                ShowInputsInMainWindow = true;
                FlyoutSectionFiltersV2InputsApplied = true;
            }

            if (!BuiltInModesSeeded)
            {
                EnsureTurkishBuiltInModes();
                BuiltInModesSeeded = true;
            }
            EnsureDefaultHotkeys();
        }

        public void NormalizeCollections()
        {
            if (DisplayProfiles == null) DisplayProfiles = new List<DisplayProfileConfig>();
            if (Presets == null) Presets = new List<PresetItem>();
            if (Schedules == null) Schedules = new List<ScheduleItem>();
            if (AppRules == null) AppRules = new List<AppRuleItem>();
            if (Triggers == null) Triggers = new TriggerSettings();
            if (Hotkeys == null) Hotkeys = new List<HotkeyBinding>();
            if (FlyoutOpacity < 0.75 || FlyoutOpacity > 1.0) FlyoutOpacity = 0.96;
            if (AccentColorHex == null) AccentColorHex = "";
            if (string.IsNullOrEmpty(ThemeMode)) ThemeMode = "system";
            if (FlyoutStyle != "windows") FlyoutStyle = "tarus";
        }

        public void ResetPresetsToDefaults()
        {
            if (Presets == null) Presets = new List<PresetItem>();
            Presets.Clear();
            EnsureTurkishBuiltInModes();
            BuiltInModesSeeded = true;
            if (Presets.Count > 0)
            {
                foreach (PresetItem p in Presets)
                {
                    if (p.BuiltInKey == "custom")
                    {
                        ActivePresetId = p.Id;
                        break;
                    }
                }
            }
        }

        public void EnsureDefaultHotkeys()
        {
            if (Hotkeys == null) Hotkeys = new List<HotkeyBinding>();

            // Normalize legacy bindings that lacked InputType
            foreach (HotkeyBinding h in Hotkeys)
            {
                if (string.IsNullOrEmpty(h.InputType)) h.InputType = "Key";
            }

            // Migrate untouched legacy PageUp/PageDown defaults or old incomplete defaults to the 4 Ctrl+Arrow defaults
            bool isLegacyDefaultPair =
                Hotkeys.Count == 2 &&
                Hotkeys[0].Ctrl && Hotkeys[0].Alt && Hotkeys[0].VirtualKey == 0x21 &&
                Hotkeys[1].Ctrl && Hotkeys[1].Alt && Hotkeys[1].VirtualKey == 0x22;

            bool hasTempShortcuts = false;
            bool hasDuplicateUp = Hotkeys.Count == 2 && Hotkeys[0].VirtualKey == 0x26 && Hotkeys[1].VirtualKey == 0x26;
            foreach (HotkeyBinding h in Hotkeys)
            {
                if (h.Action == "TempWarmer" || h.Action == "TempCooler") hasTempShortcuts = true;
            }

            if (Hotkeys.Count == 0 || isLegacyDefaultPair || hasDuplicateUp || (!DefaultHotkeysV2Applied && !hasTempShortcuts))
            {
                ResetHotkeysToDefaults();
            }
            DefaultHotkeysV2Applied = true;
        }

        public void ResetHotkeysToDefaults()
        {
            if (Hotkeys == null) Hotkeys = new List<HotkeyBinding>();
            Hotkeys.Clear();
            Hotkeys.Add(new HotkeyBinding
            {
                Enabled = true,
                InputType = "Key",
                Ctrl = true,
                Alt = false,
                Shift = false,
                VirtualKey = 0x26, // Up
                KeyName = "Up",
                Action = "BrightnessUp",
                Step = 10,
                TargetDisplay = "__ALL__"
            });
            Hotkeys.Add(new HotkeyBinding
            {
                Enabled = true,
                InputType = "Key",
                Ctrl = true,
                Alt = false,
                Shift = false,
                VirtualKey = 0x28, // Down
                KeyName = "Down",
                Action = "BrightnessDown",
                Step = 10,
                TargetDisplay = "__ALL__"
            });
            Hotkeys.Add(new HotkeyBinding
            {
                Enabled = true,
                InputType = "Key",
                Ctrl = true,
                Alt = false,
                Shift = false,
                VirtualKey = 0x25, // Left
                KeyName = "Left",
                Action = "TempWarmer",
                Step = 10,
                TargetDisplay = "__ALL__"
            });
            Hotkeys.Add(new HotkeyBinding
            {
                Enabled = true,
                InputType = "Key",
                Ctrl = true,
                Alt = false,
                Shift = false,
                VirtualKey = 0x27, // Right
                KeyName = "Right",
                Action = "TempCooler",
                Step = 10,
                TargetDisplay = "__ALL__"
            });
            Hotkeys.Add(new HotkeyBinding
            {
                Enabled = true,
                InputType = "Key",
                Ctrl = true,
                Alt = false,
                Shift = false,
                VirtualKey = 0x4D, // M
                KeyName = "M",
                Action = "CycleModes",
                Step = 10,
                TargetDisplay = "__ALL__"
            });
            DefaultHotkeysV2Applied = true;
        }

        public void EnsureTurkishBuiltInModes()
        {
            if (Presets == null) Presets = new List<PresetItem>();

            // Migrate legacy English default names to Turkish
            foreach (PresetItem p in Presets)
            {
                if (string.Equals(p.Name, "Movie night", StringComparison.OrdinalIgnoreCase))
                {
                    p.Name = "Film gecesi";
                    p.BuiltInKey = "movie";
                    p.DefaultBrightness = 25; p.DefaultContrast = 50; p.DefaultTemperature = 3600;
                    p.DefaultApplyBrightness = true; p.DefaultApplyContrast = true; p.DefaultApplyTemperature = true;
                }
                else if (string.Equals(p.Name, "Daylight work", StringComparison.OrdinalIgnoreCase))
                {
                    p.Name = "Gündüz ışığı";
                    p.BuiltInKey = "daylight";
                    p.DefaultBrightness = 90; p.DefaultContrast = 50; p.DefaultTemperature = 6500;
                    p.DefaultApplyBrightness = true; p.DefaultApplyContrast = true; p.DefaultApplyTemperature = true;
                }
                else if (string.Equals(p.Name, "Film gecesi", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(p.BuiltInKey))
                {
                    p.BuiltInKey = "movie";
                }
                else if (string.Equals(p.Name, "Gündüz ışığı", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(p.BuiltInKey))
                {
                    p.BuiltInKey = "daylight";
                }
                else if (string.Equals(p.Name, "Çalışma", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(p.BuiltInKey))
                {
                    p.BuiltInKey = "work";
                }
                else if (string.Equals(p.Name, "Özel", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(p.BuiltInKey))
                {
                    p.BuiltInKey = "custom";
                }
            }

            EnsureModeExists("movie", "Film gecesi", 25, 50, 3600);
            EnsureModeExists("daylight", "Gündüz ışığı", 90, 50, 6500);
            EnsureModeExists("work", "Çalışma", 70, 50, 5600);
            EnsureModeExists("custom", "Özel", 80, 50, 6500);
        }

        private void EnsureModeExists(string builtInKey, string name, int bright, int contrast, int temp)
        {
            foreach (PresetItem p in Presets)
            {
                if (string.Equals(p.BuiltInKey, builtInKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.DefaultBrightness == 0 && p.DefaultTemperature == 0)
                    {
                        p.DefaultBrightness = bright;
                        p.DefaultContrast = contrast;
                        p.DefaultTemperature = temp;
                        p.DefaultApplyBrightness = true;
                        p.DefaultApplyContrast = true;
                        p.DefaultApplyTemperature = true;
                    }
                    return;
                }
            }

            Presets.Add(new PresetItem
            {
                BuiltInKey = builtInKey,
                Name = name,
                TargetDisplay = "__ALL__",
                ApplyBrightness = true,
                Brightness = bright,
                ApplyContrast = true,
                Contrast = contrast,
                ApplyTemperature = true,
                Temperature = temp,
                DefaultBrightness = bright,
                DefaultContrast = contrast,
                DefaultTemperature = temp,
                DefaultApplyBrightness = true,
                DefaultApplyContrast = true,
                DefaultApplyTemperature = true
            });
        }

        public DisplayProfileConfig GetOrCreateDisplayProfile(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName)) return null;
            foreach (DisplayProfileConfig p in DisplayProfiles)
            {
                if (string.Equals(p.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            DisplayProfileConfig created = new DisplayProfileConfig { DeviceName = deviceName };
            DisplayProfiles.Add(created);
            return created;
        }
    }

    internal static class SettingsManager
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunValueName = "Parla";
        private const string LegacyAppRunValueName = "Monitarus";

        // Portable mode: if "portable.flag" exists next to Parla.exe, all data lives in a "data" folder next to the exe.
        public static bool IsPortable
        {
            get
            {
                try
                {
                    string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                    return !string.IsNullOrEmpty(exeDir) && File.Exists(Path.Combine(exeDir, "portable.flag"));
                }
                catch
                {
                    return false;
                }
            }
        }

        public static string SettingsDirectory
        {
            get
            {
                if (IsPortable)
                {
                    return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
                }
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "Parla");
            }
        }

        private static string LegacyConfigJsonPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "Monitarus", "config.json");
            }
        }

        public static string ConfigJsonPath
        {
            get { return Path.Combine(SettingsDirectory, "config.json"); }
        }

        public static AppSettings Clone(AppSettings source)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(source);
            AppSettings copy = ser.Deserialize<AppSettings>(json);
            if (copy == null) copy = new AppSettings();
            copy.NormalizeCollections();
            return copy;
        }

        public static AppSettings Load()
        {
            AppSettings settings = null;
            bool migratedFromLegacy = false;
            try
            {
                string readPath = ConfigJsonPath;
                if (!IsPortable && !File.Exists(readPath) && File.Exists(LegacyConfigJsonPath))
                {
                    readPath = LegacyConfigJsonPath;
                    migratedFromLegacy = true;
                }
                if (File.Exists(readPath))
                {
                    string json = File.ReadAllText(readPath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    settings = ser.Deserialize<AppSettings>(json);
                }
            }
            catch
            {
            }

            if (settings == null)
            {
                settings = new AppSettings();
                settings.EnsureDefaults();
            }
            else
            {
                settings.EnsureDefaults();
            }

            if (!settings.StartWithWindows)
            {
                settings.StartWithWindows = IsStartupEnabled();
            }
            Strings.Current = settings.Language == "en" ? AppLanguage.English : AppLanguage.Turkish;
            if (migratedFromLegacy)
            {
                Save(settings);
            }
            return settings;
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDirectory))
                {
                    Directory.CreateDirectory(SettingsDirectory);
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(settings);
                File.WriteAllText(ConfigJsonPath, json, Encoding.UTF8);
            }
            catch
            {
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRunValueName);
                    if (val != null && !string.IsNullOrEmpty(val.ToString())) return true;
                    object legacy = key.GetValue(LegacyAppRunValueName);
                    return legacy != null && !string.IsNullOrEmpty(legacy.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetStartupEnabled(bool enable, bool startInTray)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunRegistryPath))
                {
                    if (key == null) return false;
                    if (key.GetValue(LegacyAppRunValueName) != null)
                    {
                        key.DeleteValue(LegacyAppRunValueName, false);
                    }
                    if (enable)
                    {
                        string exePath = null;
                        try { exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; } catch { }
                        if (string.IsNullOrEmpty(exePath)) exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        string arg = startInTray ? " --minimized" : "";
                        if (StartupTask.Enable(exePath, arg.Trim()))
                        {
                            key.DeleteValue(AppRunValueName, false);
                            return true;
                        }
                        key.SetValue(AppRunValueName, "\"" + exePath + "\"" + arg);
                        EnsureStartupApproved(AppRunValueName);
                    }
                    else
                    {
                        StartupTask.Disable();
                        if (key.GetValue(AppRunValueName) != null)
                        {
                            key.DeleteValue(AppRunValueName, false);
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureStartupApproved(string valueName)
        {
            try
            {
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true))
                {
                    if (approved == null) return;
                    byte[] existing = approved.GetValue(valueName) as byte[];
                    if (existing != null && existing.Length > 0 && existing[0] != 0x02)
                    {
                        approved.SetValue(valueName, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                    }
                }
            }
            catch { }
        }
    }
}
