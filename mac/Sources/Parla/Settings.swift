import Foundation

struct InputAlias: Codable, Equatable { var code: Int; var name: String; var enabled: Bool }

struct DisplayProfile: Codable {
    var id: String
    var customName: String = ""
    var brightness: Int = 80
    var contrast: Int = 50
    var temperature: Int = 6500
    var lastInput: Int = 0
    var inputAliases: [InputAlias] = []
}

struct Preset: Codable, Identifiable {
    var id: String = UUID().uuidString
    var key: String            // movie, daylight, work, night, or custom
    var name: String
    var target: String = "__ALL__"
    var brightness: Int?
    var contrast: Int?
    var temperature: Int?
}

struct Schedule: Codable, Identifiable {
    var id: String = UUID().uuidString
    var enabled: Bool = true
    var time: String           // "HH:mm"
    var target: String = "__ALL__"
    var brightness: Int?
    var contrast: Int?
    var temperature: Int?
}

struct AppRule: Codable, Identifiable {
    var id: String = UUID().uuidString
    var enabled: Bool = true
    var bundleId: String       // e.g. "org.videolan.vlc"
    var target: String = "__ALL__"
    var brightness: Int?
    var contrast: Int?
    var temperature: Int?
}

struct AppSettings: Codable {
    var language: Lang = .tr
    var profiles: [String: DisplayProfile] = [:]
    var presets: [Preset] = AppSettings.defaultPresets()
    var schedules: [Schedule] = []
    var appRules: [AppRule] = []

    static func defaultPresets() -> [Preset] {
        [
            Preset(key: "movie", name: "movie", brightness: 25, contrast: 50, temperature: 3600),
            Preset(key: "daylight", name: "daylight", brightness: 90, contrast: 50, temperature: 6500),
            Preset(key: "work", name: "work", brightness: 70, contrast: 50, temperature: 5600),
            Preset(key: "night", name: "night", brightness: 30, contrast: nil, temperature: 3800),
        ]
    }
}

enum SettingsStore {
    static var url: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        let dir = base.appendingPathComponent("Parla", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("settings.json")
    }

    static func load() -> AppSettings {
        guard let data = try? Data(contentsOf: url),
              let s = try? JSONDecoder().decode(AppSettings.self, from: data) else { return AppSettings() }
        return s
    }

    static func save(_ s: AppSettings) {
        let enc = JSONEncoder()
        enc.outputFormatting = [.prettyPrinted, .sortedKeys]
        if let data = try? enc.encode(s) { try? data.write(to: url, options: .atomic) }
    }
}
