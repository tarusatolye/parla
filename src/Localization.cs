using System;
using System.Collections.Generic;

namespace DisplayDimmer
{
    internal enum AppLanguage
    {
        Turkish,
        English
    }

    internal static class Strings
    {
        private static AppLanguage _current = AppLanguage.Turkish;

        public static AppLanguage Current
        {
            get { return _current; }
            set { _current = value; }
        }

        public static bool IsTurkish
        {
            get { return _current == AppLanguage.Turkish; }
        }

        private static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {
            { "AppTitle", "Parla" },
            { "Brightness", "Parlaklık" },
            { "Contrast", "Kontrast" },
            { "Temperature", "Renk Sıcaklığı" },
            { "Neutral", "Nötr" },
            { "Warm", "Sıcak" },
            { "Cool", "Soğuk" },
            { "LeaveUnchanged", "Değiştirme" },
            { "Settings", "Ayarlar" },
            { "ResetLevels", "Seviyeleri sıfırla" },
            { "Close", "Kapat" },
            { "Apply", "Uygula" },
            { "ApplyNow", "Şimdi uygula" },
            { "Delete", "Sil" },
            { "DisplayPrefix", "Ekran" },
            { "AllDisplays", "Tüm ekranlar" },
            { "SelectedDisplay", "Seçili ekran" },
            { "InternalDisplay", "Dahili Ekran" },
            { "ExternalDisplay", "Harici Ekran" },
            { "NoDisplays", "Ekran bulunamadı" },
            { "ModeDdc", "Donanım (DDC/CI)" },
            { "ModeWmi", "Dahili (WMI)" },
            { "ModeSoftware", "Yazılımsal" },
            { "BadgeDdc", "DDC/CI" },
            { "BadgeWmi", "WMI" },
            { "BadgeSoftware", "Yazılım" },
            { "BadgeAll", "Tümü" },
            { "DisplayCountShort", "{0} ekran" },
            { "RefreshTooltip", "Ekranları yenile" },
            { "MinimizeTooltip", "Sistem tepsisine küçült" },
            { "CloseTooltip", "Kapat" },

            // Sidebar tabs
            { "NavDisplays", "Ekranlar" },
            { "NavPresets", "Ön Ayarlar" },
            { "NavSchedules", "Zamanlamalar" },
            { "NavAppRules", "Uygulama kuralları" },
            { "NavTriggers", "Tetikleyiciler" },
            { "NavHotkeys", "Kısayollar" },
            { "NavGeneral", "Genel" },
            { "NavAbout", "Hakkında" },

            // Displays tab
            { "ConnectedTo", "Bağlı GPU:" },
            { "NoSchedulesOrRules", "Bu ekran için zamanlama veya uygulama kuralı ayarlanmadı" },
            { "DisplayRulesSummary", "{0} zamanlama · {1} uygulama kuralı" },
            { "BrightnessControlEnabled", "Parlaklık kontrolü etkin" },
            { "UseHardwareDdc", "Donanımsal parlaklık kullan (DDC/CI)" },
            { "ConnectAnotherDisplay", "Bağlı ekran grubu oluşturmak için başka bir ekran bağlayın" },
            { "LinkedGroupReady", "{0} ekran bağlı · \"Tüm ekranlar\" seçeneğiyle birlikte kontrol edebilirsiniz" },

            // Presets tab
            { "PresetsSubtitle", "Ekran ayarlarını kaydedin ve tek tıkla geri çağırın." },
            { "ShowPresetsInMain", "Parla ana penceresinde ön ayarları göster" },
            { "ShowPresetsInMainDesc", "Ana pencerede hızlı ön ayar seçicisini göster veya gizle." },
            { "AddPreset", "Ön ayar ekle" },
            { "PresetName", "Ön ayar adı" },
            { "TargetDisplay", "Hedef ekran" },
            { "QuickPresetPlaceholder", "Ön ayar uygula..." },

            // Schedules tab
            { "NoSchedulesYet", "Henüz zamanlama ayarlanmadı" },
            { "SchedulesCount", "{0} zamanlama ayarlandı" },
            { "EmptySchedulesHint", "İlk zamanlamanızı oluşturmak için Zamanlama ekle'yi seçin." },
            { "AddSchedule", "Zamanlama ekle" },
            { "TimeLabel", "Saat (SS:DD)" },

            // App rules tab
            { "NoAppRulesYet", "Henüz uygulama kuralı ayarlanmadı" },
            { "AppRulesCount", "{0} uygulama kuralı ayarlandı" },
            { "EmptyAppRulesHint", "İlk uygulama kuralınızı oluşturmak için Kural ekle'yi seçin." },
            { "AddRule", "Kural ekle" },
            { "ProcessNameLabel", "Uygulama (.exe)" },
            { "PickRunningApp", "Çalışan seç" },

            // Triggers tab
            { "NoTriggersEnabled", "Etkin tetikleyici yok" },
            { "TriggersEnabledCount", "{0} tetikleyici etkin" },
            { "TriggerIdle", "Boşta kalma" },
            { "TriggerIdleDesc", "{0} dakika sonra · en fazla %{1} seviyesine kıs" },
            { "TriggerLock", "Windows kilidi" },
            { "TriggerLockDesc", "Bilgisayar kilitliyken %{0} seviyesine kıs" },
            { "TriggerLowBattery", "Düşük pil" },
            { "TriggerLowBatteryDesc", "%{0} ve altında %{1} seviyesine kıs" },
            { "TriggerBatteryPower", "Pil gücü" },
            { "TriggerBatteryPowerDesc", "Pilde çalışırken %{0} seviyesine kıs" },
            { "TriggerMinutes", "Bekleme (dk)" },
            { "TriggerThreshold", "Pil eşiği" },
            { "TriggerTargetBright", "Hedef parlaklık" },
            { "TriggerFooterNote", "Bir tetikleyici sona erdiğinde parlaklık mevcut ayarlarınıza ve otomasyonunuza döner." },

            // Hotkeys tab
            { "HotkeysAddedCount", "{0} kısayol eklendi." },
            { "AddHotkey", "Kısayol ekle" },
            { "ActionLabel", "Eylem" },
            { "StepLabel", "Adım" },
            { "ShortcutLabel", "Kısayol" },
            { "HotkeyRecording", "Kayıt başladı... Klavye veya fare girin (Esc: iptal)" },
            { "HotkeyClickHint", "Değiştirmek için tıklayın (klavye veya fare tekerleği)" },
            { "HotkeyUnassigned", "Atanmadı" },
            { "ResetHotkeysToDefaults", "Varsayılana döndür" },
            { "Confirm", "Onayla" },
            { "Reject", "Vazgeç" },
            { "ActionBrightUp", "Parlaklık artır" },
            { "ActionBrightDown", "Parlaklık azalt" },
            { "ActionContrastUp", "Kontrast artır" },
            { "ActionContrastDown", "Kontrast azalt" },
            { "ActionTempWarmer", "Sıcaklık azalt (Sıcak)" },
            { "ActionTempCooler", "Sıcaklık artır (Soğuk)" },
            { "ActionReset", "Seviyeleri sıfırla" },
            { "ActionCycleModes", "Modlar arası geçiş" },
            { "ActionSetBrightnessPercent", "Parlaklık yüzdesi belirle" },
            { "ActionSwitchDisplay", "Ekranlar arası geçiş" },
            { "ActionCycleInput", "Cihazlar arası geçiş (Giriş)" },
            { "ActionSetInput", "Belirli cihaza geçiş (Giriş)" },
            { "ActionPreviousInput", "Önceki cihaza geçiş" },
            { "ModeChangedLabel", "Mod" },
            { "InputSourceLabel", "Giriş Kaynağı" },
            { "InputSourceSub", "Bu monitörde bağlı cihazlar arasında DDC/CI (VCP 0x60) ile geçiş yapın veya isimlendirin." },
            { "InputAliasHint", "Özel ad (örn: PS5)" },
            { "InputChangedOsd", "Giriş kaynağı" },
            { "DisplaySelectedOsd", "Seçili ekran" },

            // Test screen calibration
            { "TestScreenTitle", "Ekran kalibrasyon testi" },
            { "TestScreenDesc", "Ön ayarlarınızı parlaklık, siyah seviyesi, kontrast ve okuma rahatlığına göre test etmek için tam ekran kalibrasyon desenini açın." },
            { "TestScreenOpen", "Test Ekranını Aç" },
            { "TestScreenHeader", "Parla · Ekran Kalibrasyon Testi" },
            { "TestScreenSub", "Yukarıdaki kaydırıcıları ayarlayarak tüm ton ve okuma basamaklarını net görebildiğiniz noktayı bulun. Kapatmak için Esc tuşuna basın." },
            { "TestScreenGrayScale", "Siyah Seviyesi ve Gri Ton Basamakları (%0 – %100)" },
            { "TestScreenColors", "Renk ve Doygunluk Geçişleri" },
            { "TestScreenReading", "Okunabilirlik ve Kontrast Örnekleri (Koyu / Açık)" },
            { "TestScreenPatternAll", "Tam Kalibrasyon" },
            { "TestScreenPatternDark", "Karanlık / Siyah" },
            { "TestScreenPatternRead", "Okuma / Sıcaklık" },
            { "TestScreenPatternScenes", "Sahneler / Fotoğraflar" },
            { "TestScreenPresetsLabel", "Ön Ayar Modları:" },
            { "TestScreenScenesTitle", "Mod ve Sahne Kalibrasyon Görselleri (16:9 HD/4K)" },
            { "TestScreenRefChartTitle", "Tam Aralık Kalibrasyon & Renk Doğruluk Şeması" },
            { "TestScreenPickCustomImage", "Özel Görsel Seç..." },
            { "TestScreenClearCustomImage", "Sıfırla" },
            { "SceneNight", "Gece · Karanlık & Yıldız Işığı" },
            { "SceneDaylight", "Aydınlık · Gün Işığı & Beyaz Dengesi" },
            { "SceneDesert", "Çöl · Sıcak Altın Saat" },
            { "SceneForest", "Orman · Doğal Yeşil & Sis" },
            { "SceneCinema", "Film · Sinematik Kontrast" },
            { "SceneGaming", "Oyun · HDR & Keskinlik" },

            // General tab
            { "TabBehavior", "Davranış" },
            { "TabAppearance", "Görünüm" },
            { "AppBehaviorTitle", "Uygulama davranışı" },
            { "AppBehaviorDesc", "Uygulamanın nasıl başlayacağını ve penceresini nasıl göstereceğini seçin." },
            { "StartWithWindows", "Windows ile başlat" },
            { "LaunchBehavior", "Başlangıç davranışı:" },
            { "StartInTray", "Sistem tepsisinde başlat" },
            { "ShowWindow", "Pencereyi göster" },
            { "ShowTrayIcon", "Sistem tepsisi simgesini göster" },
            { "AutoHideFromTray", "Tepsiden açıldığında dışarı tıklayınca otomatik gizle" },
            { "BrieflyShowOnChange", "Seviyeler değiştiğinde Parla bildirimini kısaca göster" },
            { "BrightnessBehaviorTitle", "Parlaklık davranışı" },
            { "BrightnessBehaviorDesc", "Parlaklığın ekranlarda nasıl geri yükleneceğini ve ayarlanacağını seçin." },
            { "ReapplyOnLaunch", "Açılışta kayıtlı parlaklığı yeniden uygula" },
            { "RestoreHwOnExit", "Çıkışta donanım parlaklığını geri yükle (DDC/CI ve WMI)" },
            { "KeepGroupDiff", "Ekran gruplarını ayarlarken parlaklık farklarını koru" },
            { "ExtraSoftProtect", "Ekstra yazılımsal karartma koruması (en az %15)" },
            { "AutomationTitle", "Otomasyon ve kısayollar" },
            { "AutomationDesc", "Otomasyonları ve klavye kısayollarını açın veya kapatın." },
            { "AdvancedTitle", "Gelişmiş" },
            { "UseEnhancedDimming", "Gelişmiş yazılımsal karartmayı kullan (Gamma + Overlay)" },
            { "UseOverlayForTemp", "Renk sıcaklığını katmanla uygula (Alt+Tab sıfırlamasını önler)" },
            { "LocalAutomationTitle", "Yerel otomasyon (CLI)" },
            { "LocalAutomationDesc", "Ekranlarınızı betikler ve komut satırı araçlarıyla kontrol edin:" },

            // Appearance sub-tab
            { "LanguageLabel", "Dil / Language" },
            { "LanguageDesc", "Arayüz dilini anında değiştirin." },
            { "ThemeLabel", "Tema" },
            { "ThemeDesc", "Sistem teması Windows görev çubuğu rengini otomatik algılar; ayrıca Tarus temalarını seçebilirsiniz." },
            { "ThemeSystem", "Sistem" },
            { "ThemeDark", "Karanlık" },
            { "ThemeModern", "Modern" },
            { "ThemeSage", "Adaçayı" },
            { "ThemeOcean", "Okyanus" },
            { "ThemeForest", "Orman" },
            { "ThemeSunset", "Günbatımı" },
            { "ThemeViolet", "Menekşe" },
            { "ThemeSand", "Kum" },
            { "ThemeAccentDefault", "Tema varsayılanı" },
            { "FlyoutStyleLabel", "Pencere stili" },
            { "FlyoutStyleDesc", "Parla penceresinin g\u00f6r\u00fcn\u00fcm\u00fc: Tarus (varsay\u0131lan) veya Windows tasar\u0131m\u0131." },
            { "FlyoutStyleTarus", "Tarus" },
            { "FlyoutStyleWindows", "Windows" },
            { "WinFlyoutTitle", "Parlakl\u0131\u011f\u0131 Ayarla" },
            { "WinLinkTooltip", "T\u00fcm ekranlar\u0131 ba\u011fla" },
            { "TestNow", "Test et" },
            { "CopyCommands", "Kopyala" },
            { "Copied", "Kopyalandı" },
            { "ScanDisplays", "Yeni ekran tara" },
            { "ActivateAllGroup", "Tüm ekranlar grubuna geç" },
            { "AutoSaveActive", "Değişiklikler anında kaydedilir" },
            { "FlyoutOpacityLabel", "Pencere saydamlığı" },
            { "AccentColorLabel", "Vurgu rengi" },
            { "ShowModeBadgeLabel", "Üst barda kontrol modu etiketini göster (DDC/CI, WMI, Yazılım)" },

            // About tab
            { "AboutTagline", "Tarus ekran kontrol aracı · Harici ve dahili ekranlar için donanımsal (DDC/CI, WMI) ve yazılımsal parlaklık, kontrast, renk sıcaklığı ve otomasyon." },
            { "AboutVersion", "Sürüm" },
            { "AboutPublisher", "Yayıncı: tarusatolye" },
            { "AboutCopyright", "© 2026 tarusatolye" },
            { "AboutLicenseTitle", "Lisans" },
            { "AboutLicenseDesc", "Açık kaynaklı ve ücretsiz masaüstü aracı." },
            { "AboutEngineTitle", "Altyapı" },
            { "AboutEngineDesc", "DDC/CI, WMI, Gamma Ramp, WPF (.NET)" },
            { "AboutPrivacyTitle", "Gizlilik ve Yerel Çalışma" },
            { "AboutPrivacyDesc", "Parla tamamen yerelde çalışır; hiçbir kullanım verisini veya telemetriyi uzak sunuculara aktarmaz." },
            { "AboutConfigPath", "Ayar dosyası" },
            { "OpenConfigFolder", "Ayar klasörünü aç" },
            { "AboutContactTitle", "Web ve Geri Bildirim" },
            { "AboutContactDesc", "Öneri, hata bildirimi veya destek için bizimle iletişime geçebilirsiniz." },

            // Tray & status
            { "TrayOpen", "Parla'yı Aç" },
            { "TraySettings", "Parla Ayarları" },
            { "TrayRefresh", "Ekranları Yenile" },
            { "TrayWindowsDisplay", "Windows Ekran Ayarları" },
            { "TrayReset", "Seviyeleri Sıfırla" },
            { "TrayExit", "Parla'dan Çık" },
            { "TrayScrollStepLabel", "Tepsi İkonu Scroll Adımı" },
            { "ModesLabel", "Modlar" },
            { "FilterTooltip", "Görünür bölümleri filtrele" },
            { "FilterHeader", "Görünür bölümler" },
            { "ResetModeTooltip", "Seçili modu varsayılan değerine sıfırla" },
            { "UndoResetModeTooltip", "Sıfırlamayı geri al" },
            { "StatusModeReset", "{0} modu sıfırlandı" },
            { "StatusModeUndo", "{0} sıfırlaması geri alındı" },
            { "StatusUpdated", "Ekranlar güncellendi" },
            { "StatusReset", "Seviyeler sıfırlandı" },
            { "StatusSettingsSaved", "Ayarlar uygulandı" },
            { "StatusPresetApplied", "Ön ayar uygulandı: {0}" },
            { "StatusHotkeyError", "Bazı kısayollar başka uygulama tarafından kullanılıyor" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "AppTitle", "Parla" },
            { "Brightness", "Brightness" },
            { "Contrast", "Contrast" },
            { "Temperature", "Temperature" },
            { "Neutral", "Neutral" },
            { "Warm", "Warm" },
            { "Cool", "Cool" },
            { "LeaveUnchanged", "Leave unchanged" },
            { "Settings", "Settings" },
            { "ResetLevels", "Reset levels" },
            { "Close", "Close" },
            { "Apply", "Apply" },
            { "ApplyNow", "Apply now" },
            { "Delete", "Delete" },
            { "DisplayPrefix", "Display" },
            { "AllDisplays", "All displays" },
            { "SelectedDisplay", "Selected display" },
            { "InternalDisplay", "Built-in Display" },
            { "ExternalDisplay", "External Display" },
            { "NoDisplays", "No displays found" },
            { "ModeDdc", "Hardware (DDC/CI)" },
            { "ModeWmi", "Built-in (WMI)" },
            { "ModeSoftware", "Software" },
            { "BadgeDdc", "DDC/CI" },
            { "BadgeWmi", "WMI" },
            { "BadgeSoftware", "Software" },
            { "BadgeAll", "All" },
            { "DisplayCountShort", "{0} display(s)" },
            { "RefreshTooltip", "Refresh displays" },
            { "MinimizeTooltip", "Minimize to tray" },
            { "CloseTooltip", "Close" },

            // Sidebar tabs
            { "NavDisplays", "Displays" },
            { "NavPresets", "Presets" },
            { "NavSchedules", "Schedules" },
            { "NavAppRules", "App rules" },
            { "NavTriggers", "Triggers" },
            { "NavHotkeys", "Hotkeys" },
            { "NavGeneral", "General" },
            { "NavAbout", "About" },

            // Displays tab
            { "ConnectedTo", "Connected to:" },
            { "NoSchedulesOrRules", "No schedules or app rules set up for this display" },
            { "DisplayRulesSummary", "{0} schedules · {1} app rules" },
            { "BrightnessControlEnabled", "Brightness control enabled" },
            { "UseHardwareDdc", "Use hardware brightness (DDC/CI)" },
            { "ConnectAnotherDisplay", "Connect another display to create a linked display group" },
            { "LinkedGroupReady", "{0} displays connected · control them together using \"All displays\"" },

            // Presets tab
            { "PresetsSubtitle", "Save display settings and recall them together." },
            { "ShowPresetsInMain", "Show presets in Parla" },
            { "ShowPresetsInMainDesc", "Show or hide the preset shortcut in the main window." },
            { "AddPreset", "Add preset" },
            { "PresetName", "Preset name" },
            { "TargetDisplay", "Target display" },
            { "QuickPresetPlaceholder", "Apply preset..." },

            // Schedules tab
            { "NoSchedulesYet", "No schedules set up yet" },
            { "SchedulesCount", "{0} schedule(s) configured" },
            { "EmptySchedulesHint", "Choose Add schedule to create your first schedule." },
            { "AddSchedule", "Add schedule" },
            { "TimeLabel", "Time (HH:mm)" },

            // App rules tab
            { "NoAppRulesYet", "No app rules set up yet" },
            { "AppRulesCount", "{0} app rule(s) configured" },
            { "EmptyAppRulesHint", "Choose Add rule to create your first app rule." },
            { "AddRule", "Add rule" },
            { "ProcessNameLabel", "Application (.exe)" },
            { "PickRunningApp", "Pick running" },

            // Triggers tab
            { "NoTriggersEnabled", "No triggers enabled" },
            { "TriggersEnabledCount", "{0} trigger(s) enabled" },
            { "TriggerIdle", "Idle" },
            { "TriggerIdleDesc", "After {0} minutes · dim to at most {1}%" },
            { "TriggerLock", "Windows lock" },
            { "TriggerLockDesc", "Dim to {0}% while this PC is locked" },
            { "TriggerLowBattery", "Low battery" },
            { "TriggerLowBatteryDesc", "Dim to {1}% at or below {0}%" },
            { "TriggerBatteryPower", "Battery power" },
            { "TriggerBatteryPowerDesc", "Dim to {0}% while running on battery" },
            { "TriggerMinutes", "Idle time (min)" },
            { "TriggerThreshold", "Battery threshold" },
            { "TriggerTargetBright", "Target brightness" },
            { "TriggerFooterNote", "When a trigger ends, brightness follows your current settings and automation." },

            // Hotkeys tab
            { "HotkeysAddedCount", "{0} hotkeys added." },
            { "AddHotkey", "Add hotkey" },
            { "ActionLabel", "Action" },
            { "StepLabel", "Step" },
            { "ShortcutLabel", "Shortcut" },
            { "HotkeyRecording", "Recording... Press key or scroll mouse (Esc: cancel)" },
            { "HotkeyClickHint", "Click to record (keyboard or mouse wheel)" },
            { "HotkeyUnassigned", "Not assigned" },
            { "ResetHotkeysToDefaults", "Reset to defaults" },
            { "Confirm", "Confirm" },
            { "Reject", "Cancel" },
            { "ActionBrightUp", "Brightness up" },
            { "ActionBrightDown", "Brightness down" },
            { "ActionContrastUp", "Contrast up" },
            { "ActionContrastDown", "Contrast down" },
            { "ActionTempWarmer", "Temperature down (Warmer)" },
            { "ActionTempCooler", "Temperature up (Cooler)" },
            { "ActionReset", "Reset levels" },
            { "ActionCycleModes", "Cycle modes" },
            { "ActionSetBrightnessPercent", "Set brightness percentage" },
            { "ActionSwitchDisplay", "Switch active display" },
            { "ActionCycleInput", "Cycle input source (device)" },
            { "ActionSetInput", "Switch to specific input (device)" },
            { "ActionPreviousInput", "Switch to previous input" },
            { "ModeChangedLabel", "Mode" },
            { "InputSourceLabel", "Input Source" },
            { "InputSourceSub", "Switch between connected devices via DDC/CI (VCP 0x60) or assign custom device names." },
            { "InputAliasHint", "Custom name (e.g. PS5)" },
            { "InputChangedOsd", "Input source" },
            { "DisplaySelectedOsd", "Selected display" },

            // General tab
            { "TabBehavior", "Behavior" },
            { "TabAppearance", "Appearance" },
            { "AppBehaviorTitle", "App behavior" },
            { "AppBehaviorDesc", "Choose how the app starts and shows its window." },
            { "StartWithWindows", "Start with Windows" },
            { "LaunchBehavior", "Launch behavior:" },
            { "StartInTray", "Start in tray" },
            { "ShowWindow", "Show window" },
            { "ShowTrayIcon", "Show tray icon" },
            { "AutoHideFromTray", "Automatically hide when opened from tray" },
            { "BrieflyShowOnChange", "Briefly show Parla HUD when levels change" },
            { "BrightnessBehaviorTitle", "Brightness behavior" },
            { "BrightnessBehaviorDesc", "Choose how brightness is restored and adjusted across displays." },
            { "ReapplyOnLaunch", "Reapply saved brightness on launch" },
            { "RestoreHwOnExit", "Restore hardware brightness on exit (DDC/CI and WMI)" },
            { "KeepGroupDiff", "Keep brightness differences when adjusting display groups" },
            { "ExtraSoftProtect", "Extra software dimming protection (min 15%)" },
            { "AutomationTitle", "Automation and hotkeys" },
            { "AutomationDesc", "Turn automation and keyboard shortcuts on or off." },
            { "AdvancedTitle", "Advanced" },
            { "UseEnhancedDimming", "Use enhanced software dimming (Gamma + Overlay)" },
            { "UseOverlayForTemp", "Apply color temperature via overlay (prevents Alt+Tab reset)" },
            { "LocalAutomationTitle", "Local automation (CLI)" },
            { "LocalAutomationDesc", "Control your displays with scripts and command-line tools:" },

            // Appearance sub-tab
            { "LanguageLabel", "Language / Dil" },
            { "LanguageDesc", "Switch interface language immediately." },
            { "ThemeLabel", "Theme" },
            { "ThemeDesc", "System theme matches the Windows taskbar color automatically, or pick any Tarus theme." },
            { "ThemeSystem", "System" },
            { "ThemeDark", "Dark" },
            { "ThemeModern", "Modern" },
            { "ThemeSage", "Sage" },
            { "ThemeOcean", "Ocean" },
            { "ThemeForest", "Forest" },
            { "ThemeSunset", "Sunset" },
            { "ThemeViolet", "Violet" },
            { "ThemeSand", "Sand" },
            { "ThemeAccentDefault", "Theme default" },
            { "FlyoutStyleLabel", "Window style" },
            { "FlyoutStyleDesc", "Look of the Parla flyout: Tarus (default) or Windows design." },
            { "FlyoutStyleTarus", "Tarus" },
            { "FlyoutStyleWindows", "Windows" },
            { "WinFlyoutTitle", "Adjust Brightness" },
            { "WinLinkTooltip", "Link all displays" },
            { "TestNow", "Test" },
            { "CopyCommands", "Copy" },
            { "Copied", "Copied" },
            { "ScanDisplays", "Scan for displays" },
            { "ActivateAllGroup", "Switch to All displays" },
            { "AutoSaveActive", "Changes apply automatically" },
            { "FlyoutOpacityLabel", "Flyout opacity" },
            { "AccentColorLabel", "Accent color" },
            { "ShowModeBadgeLabel", "Show control mode badge in header (DDC/CI, WMI, Software)" },

            // About tab
            { "AboutTagline", "Tarus display utility · Hardware (DDC/CI, WMI) and software brightness, contrast, color temperature, and automation control." },
            { "AboutVersion", "Version" },
            { "AboutPublisher", "Publisher: tarusatolye" },
            { "AboutCopyright", "© 2026 tarusatolye" },
            { "AboutLicenseTitle", "License" },
            { "AboutLicenseDesc", "Free desktop utility by Tarus." },
            { "AboutEngineTitle", "Core Stack" },
            { "AboutEngineDesc", "DDC/CI, WMI, Gamma Ramp, WPF (.NET)" },
            { "AboutPrivacyTitle", "Privacy & Local Operation" },
            { "AboutPrivacyDesc", "Parla runs 100% locally and never transmits usage data or telemetry to any remote server." },
            { "AboutConfigPath", "Settings file" },
            { "OpenConfigFolder", "Open settings folder" },
            { "AboutContactTitle", "Website & Feedback" },
            { "AboutContactDesc", "Reach out for suggestions, bug reports, or support." },

            // Tray & status
            { "TrayOpen", "Open Parla" },
            { "TraySettings", "Parla Settings" },
            { "TrayRefresh", "Refresh Displays" },
            { "TrayWindowsDisplay", "Windows Display Settings" },
            { "TrayReset", "Reset Levels" },
            { "TrayExit", "Exit Parla" },
            { "TrayScrollStepLabel", "Tray Icon Scroll Step" },
            { "ModesLabel", "Modes" },
            { "FilterTooltip", "Filter visible sections" },
            { "FilterHeader", "Visible sections" },
            { "ResetModeTooltip", "Reset selected mode to its defaults" },
            { "UndoResetModeTooltip", "Undo reset" },
            { "StatusModeReset", "{0} mode reset" },
            { "StatusModeUndo", "{0} reset undone" },
            { "StatusUpdated", "Displays refreshed" },
            { "StatusReset", "Levels reset" },
            { "StatusSettingsSaved", "Settings applied" },
            { "StatusPresetApplied", "Preset applied: {0}" },
            { "StatusHotkeyError", "Some hotkeys are in use by another app" },

            // Test screen calibration
            { "TestScreenTitle", "Display calibration test" },
            { "TestScreenDesc", "Open a full-screen calibration pattern to tune presets for brightness, black levels, contrast, and reading comfort." },
            { "TestScreenOpen", "Open Test Screen" },
            { "TestScreenHeader", "Parla · Display Calibration Test" },
            { "TestScreenSub", "Adjust the sliders above until every tone step and text block is clearly legible. Press Esc to close." },
            { "TestScreenGrayScale", "Black Level & Grayscale Steps (0% – 100%)" },
            { "TestScreenColors", "Color & Saturation Gradients" },
            { "TestScreenReading", "Readability & Contrast Samples (Dark / Light)" },
            { "TestScreenPatternAll", "Full Suite" },
            { "TestScreenPatternDark", "Shadow / Black" },
            { "TestScreenPatternRead", "Reading / Warmth" },
            { "TestScreenPatternScenes", "Scenes / Photos" },
            { "TestScreenPresetsLabel", "Preset Modes:" },
            { "TestScreenScenesTitle", "Mode & Scene Calibration Photos (16:9 HD/4K)" },
            { "TestScreenRefChartTitle", "Full-Range Reference Color & Sharpness Chart" },
            { "TestScreenPickCustomImage", "Pick Custom Image..." },
            { "TestScreenClearCustomImage", "Reset" },
            { "SceneNight", "Night · Deep Shadows & Warm Lamp" },
            { "SceneDaylight", "Daylight · Highlights & White Balance" },
            { "SceneDesert", "Desert · Warm Golden Hour" },
            { "SceneForest", "Forest · Natural Greens & Mist" },
            { "SceneCinema", "Cinema · Film Contrast & Bokeh" },
            { "SceneGaming", "Gaming · HDR Edge & Color" }
        };

        public static string Get(string key)
        {
            Dictionary<string, string> table = _current == AppLanguage.Turkish ? Tr : En;
            string val;
            if (table.TryGetValue(key, out val))
            {
                return val;
            }
            return key;
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(Get(key), args);
        }

        public static string FormatAction(string action)
        {
            switch (action)
            {
                case "BrightnessUp": return Get("ActionBrightUp");
                case "BrightnessDown": return Get("ActionBrightDown");
                case "ContrastUp": return Get("ActionContrastUp");
                case "ContrastDown": return Get("ActionContrastDown");
                case "TempWarmer": return Get("ActionTempWarmer");
                case "TempCooler": return Get("ActionTempCooler");
                case "ResetLevels": return Get("ActionReset");
                case "CycleModes": return Get("ActionCycleModes");
                case "SetBrightnessPercent": return Get("ActionSetBrightnessPercent");
                case "SwitchDisplay": return Get("ActionSwitchDisplay");
                case "CycleInput": return Get("ActionCycleInput");
                case "SetInput": return Get("ActionSetInput");
                case "PreviousInput": return Get("ActionPreviousInput");
                default: return action;
            }
        }

        public static string FormatKelvin(int kelvin)
        {
            string formatted = _current == AppLanguage.Turkish
                ? kelvin.ToString("#,0").Replace(",", ".")
                : kelvin.ToString("#,0");

            if (Math.Abs(kelvin - 6500) <= 100)
            {
                return string.Format("{0} · {1} K", Get("Neutral"), formatted);
            }
            if (kelvin < 6500)
            {
                return string.Format("{0} · {1} K", Get("Warm"), formatted);
            }
            return string.Format("{0} · {1} K", Get("Cool"), formatted);
        }

        public static string FormatContrast(int contrast)
        {
            if (contrast == 50)
            {
                return string.Format("{0} · {1}%", Get("Neutral"), contrast);
            }
            return string.Format("{0}%", contrast);
        }
    }
}
