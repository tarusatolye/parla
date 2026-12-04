import Foundation

enum Lang: String, Codable { case tr, en }

enum L10n {
    static var current: Lang = .tr

    private static let tr: [String: String] = [
        "allDisplays": "Tüm ekranlar", "brightness": "Parlaklık", "contrast": "Kontrast", "temperature": "Renk Sıcaklığı",
        "input": "Giriş Kaynağı", "presets": "Modlar", "internal": "Dahili Ekran", "external": "Harici Ekran",
        "ddc": "DDC/CI", "software": "Yazılım", "builtin": "Dahili", "noDisplays": "Ekran bulunamadı",
        "refresh": "Ekranları yenile", "quit": "Çık", "language": "Dil", "reset": "Sıfırla",
        "movie": "Film", "daylight": "Gün ışığı", "work": "Çalışma", "night": "Gece",
        "schedules": "Zamanlamalar", "settings": "Ayarlar", "launchAtLogin": "Girişte başlat", "about": "Parla hakkında",
        "noDdc": "Bu ekran DDC/CI desteklemiyor; yazılımsal karartma kullanılıyor.",
    ]
    private static let en: [String: String] = [
        "allDisplays": "All displays", "brightness": "Brightness", "contrast": "Contrast", "temperature": "Color Temperature",
        "input": "Input Source", "presets": "Modes", "internal": "Built-in Display", "external": "External Display",
        "ddc": "DDC/CI", "software": "Software", "builtin": "Built-in", "noDisplays": "No displays found",
        "refresh": "Refresh displays", "quit": "Quit", "language": "Language", "reset": "Reset",
        "movie": "Movie", "daylight": "Daylight", "work": "Work", "night": "Night",
        "schedules": "Schedules", "settings": "Settings", "launchAtLogin": "Launch at login", "about": "About Parla",
        "noDdc": "This display does not support DDC/CI; using software dimming.",
    ]

    static func t(_ key: String) -> String {
        (current == .tr ? tr[key] : en[key]) ?? key
    }
}
