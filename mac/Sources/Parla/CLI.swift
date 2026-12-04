import Foundation

enum CLI {
    /// Returns true when a CLI command was handled (app must not start the UI).
    static func run(_ args: [String]) -> Bool {
        guard let cmd = args.first, cmd.hasPrefix("--") else { return false }
        let known = ["--probe", "--self-test", "--set-brightness", "--set-contrast", "--set-temp", "--apply-preset", "--help"]
        guard known.contains(cmd) else { return false }

        var settings = SettingsStore.load()
        L10n.current = settings.language
        let mgr = DisplayManager(settings: settings)

        func option(_ name: String) -> String? {
            guard let i = args.firstIndex(of: name), i + 1 < args.count else { return nil }
            return args[i + 1]
        }
        let target = option("--display") ?? "__ALL__"

        switch cmd {
        case "--help":
            print("""
            Parla (macOS)
              --probe                      list displays and control modes
              --self-test                  run internal checks
              --set-brightness N [--display NAME]
              --set-contrast N   [--display NAME]
              --set-temp K       [--display NAME]
              --apply-preset NAME
            """)
        case "--probe":
            mgr.refresh()
            for d in mgr.displays {
                print("\(d.systemName) [\(d.id)] mode=\(d.mode) builtin=\(d.isBuiltin) brightness=\(d.brightness) contrast=\(d.contrast) input=\(d.inputCode)")
            }
            if mgr.displays.isEmpty { print("no displays") }
        case "--self-test":
            return selfTest()
        default:
            guard args.count >= 2, let n = Int(args[1]) ?? (cmd == "--apply-preset" ? 0 : nil) else {
                FileHandle.standardError.write(Data("missing value\n".utf8)); exit(2)
            }
            mgr.refresh(readHardware: false)
            switch cmd {
            case "--set-brightness": mgr.applyLevels(target: target, brightness: n, contrast: nil, temperature: nil)
            case "--set-contrast": mgr.applyLevels(target: target, brightness: nil, contrast: n, temperature: nil)
            case "--set-temp": mgr.applyLevels(target: target, brightness: nil, contrast: nil, temperature: n)
            default:
                if let p = settings.presets.first(where: { $0.key.caseInsensitiveCompare(args[1]) == .orderedSame || $0.name.caseInsensitiveCompare(args[1]) == .orderedSame }) {
                    mgr.apply(p)
                } else { FileHandle.standardError.write(Data("preset not found\n".utf8)); exit(1) }
            }
            mgr.flush()
            mgr.save()
        }
        settings = mgr.settings
        return true
    }

    private static func selfTest() -> Bool {
        var failures = 0
        func check(_ name: String, _ ok: Bool) { print((ok ? "PASS " : "FAIL ") + name); if !ok { failures += 1 } }
        let neutral = Gamma.kelvinToRGB(6500)
        check("6500K neutral", abs(neutral.r - 1) < 0.01 && abs(neutral.g - 1) < 0.01 && abs(neutral.b - 1) < 0.01)
        let warm = Gamma.kelvinToRGB(3000)
        check("3000K is warm (r>b)", warm.r > warm.b)
        let cool = Gamma.kelvinToRGB(9300)
        check("9300K is cool (b>r)", cool.b > cool.r)
        let data = try? JSONEncoder().encode(AppSettings())
        check("settings round-trip", data.flatMap { try? JSONDecoder().decode(AppSettings.self, from: $0) } != nil)
        check("default presets", AppSettings().presets.count == 4)
        if failures > 0 { exit(1) }
        return true
    }
}
