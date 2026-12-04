import AppKit
import CoreGraphics
import Foundation

enum ControlMode { case ddc, builtin, software }

enum DisplayServices {
    private typealias GetFn = @convention(c) (CGDirectDisplayID, UnsafeMutablePointer<Float>) -> Int32
    private typealias SetFn = @convention(c) (CGDirectDisplayID, Float) -> Int32
    private static let handle = dlopen("/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices", RTLD_LAZY)
    private static let getFn: GetFn? = handle.flatMap { dlsym($0, "DisplayServicesGetBrightness") }.map { unsafeBitCast($0, to: GetFn.self) }
    private static let setFn: SetFn? = handle.flatMap { dlsym($0, "DisplayServicesSetBrightness") }.map { unsafeBitCast($0, to: SetFn.self) }

    static var available: Bool { getFn != nil && setFn != nil }
    static func get(_ id: CGDirectDisplayID) -> Int? {
        guard let f = getFn else { return nil }
        var v: Float = 0
        return f(id, &v) == 0 ? Int((v * 100).rounded()) : nil
    }
    static func set(_ id: CGDirectDisplayID, _ pct: Int) -> Bool {
        guard let f = setFn else { return false }
        return f(id, Float(max(0, min(100, pct))) / 100) == 0
    }
}

final class DisplayDevice: ObservableObject, Identifiable {
    let id: String               // stable key: vendor-model-serial
    let cgID: CGDirectDisplayID
    let isBuiltin: Bool
    let systemName: String
    var ddc: DDCChannel?
    @Published var mode: ControlMode
    @Published var brightness: Int
    @Published var contrast: Int
    @Published var temperature: Int
    @Published var inputCode: Int = 0
    @Published var supportedInputs: [Int] = []
    var hasContrast = false

    init(id: String, cgID: CGDirectDisplayID, isBuiltin: Bool, name: String, ddc: DDCChannel?, mode: ControlMode,
         brightness: Int, contrast: Int, temperature: Int) {
        self.id = id; self.cgID = cgID; self.isBuiltin = isBuiltin; self.systemName = name
        self.ddc = ddc; self.mode = mode
        self.brightness = brightness; self.contrast = contrast; self.temperature = temperature
    }
}

final class DisplayManager: ObservableObject {
    @Published var displays: [DisplayDevice] = []
    @Published var settings: AppSettings
    private let queue = DispatchQueue(label: "parla.ddc", qos: .userInitiated)
    private var pending: [String: DispatchWorkItem] = [:]

    init(settings: AppSettings) { self.settings = settings }

    func save() { SettingsStore.save(settings) }

    // MARK: Enumeration

    func refresh(readHardware: Bool = true) {
        let externals = DDCScanner.externalChannels()
        var extIndex = 0
        var list: [DisplayDevice] = []
        var count: UInt32 = 0
        CGGetOnlineDisplayList(0, nil, &count)
        var ids = [CGDirectDisplayID](repeating: 0, count: Int(count))
        CGGetOnlineDisplayList(count, &ids, &count)

        for cg in ids.prefix(Int(count)) {
            let builtin = CGDisplayIsBuiltin(cg) != 0
            let key = "\(CGDisplayVendorNumber(cg))-\(CGDisplayModelNumber(cg))-\(CGDisplaySerialNumber(cg))"
            let name = screenName(for: cg) ?? (builtin ? L10n.t("internal") : L10n.t("external"))
            let prof = settings.profiles[key] ?? DisplayProfile(id: key)

            var ddc: DDCChannel?
            var mode: ControlMode = .software
            if builtin {
                mode = DisplayServices.get(cg) != nil ? .builtin : .software
            } else if extIndex < externals.count {
                ddc = externals[extIndex]; extIndex += 1
                mode = .ddc
            }
            let dev = DisplayDevice(id: key, cgID: cg, isBuiltin: builtin, name: name, ddc: ddc, mode: mode,
                                    brightness: prof.brightness, contrast: prof.contrast, temperature: prof.temperature)
            if readHardware {
                if mode == .builtin, let b = DisplayServices.get(cg) { dev.brightness = b }
                if mode == .ddc, let ch = ddc {
                    if let b = ch.get(VCP.brightness) {
                        dev.brightness = b.max > 0 ? Int((Double(b.current) / Double(b.max) * 100).rounded()) : b.current
                    } else { dev.mode = .software }          // no DDC reply → software fallback
                    if let c = ch.get(VCP.contrast) {
                        dev.hasContrast = true
                        dev.contrast = c.max > 0 ? Int((Double(c.current) / Double(c.max) * 100).rounded()) : c.current
                    }
                    if let i = ch.get(VCP.inputSource) { dev.inputCode = i.current & 0xFF }
                }
            }
            if dev.inputCode == 0 { dev.inputCode = prof.lastInput }
            dev.supportedInputs = ddc != nil ? knownInputs.map { $0.code } : []
            list.append(dev)
        }
        // Built-in first, then externals by name
        displays = list.sorted { ($0.isBuiltin ? 0 : 1, $0.systemName) < ($1.isBuiltin ? 0 : 1, $1.systemName) }
        applyAllGamma()
    }

    private func screenName(for id: CGDirectDisplayID) -> String? {
        for s in NSScreen.screens {
            if let n = s.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber, n.uint32Value == id {
                return s.localizedName
            }
        }
        return nil
    }

    func displayName(_ d: DisplayDevice) -> String {
        let custom = settings.profiles[d.id]?.customName ?? ""
        return custom.isEmpty ? d.systemName : custom
    }

    // MARK: Setting values

    func setBrightness(_ d: DisplayDevice, _ v: Int) {
        let v = max(0, min(100, v))
        d.brightness = v
        persist(d)
        switch d.mode {
        case .ddc:
            // DDC writes are slow; debounce so a slider drag does not flood the bus.
            debounce("b-\(d.id)") { [weak d] in
                guard let d, let ch = d.ddc else { return }
                _ = ch.set(VCP.brightness, v)
            }
        case .builtin:
            if !DisplayServices.set(d.cgID, v) { applyGamma(d) }
        case .software:
            applyGamma(d)
        }
    }

    func setContrast(_ d: DisplayDevice, _ v: Int) {
        let v = max(0, min(100, v))
        d.contrast = v
        persist(d)
        debounce("c-\(d.id)") { [weak d] in _ = d?.ddc?.set(VCP.contrast, v) }
    }

    func setTemperature(_ d: DisplayDevice, _ kelvin: Int) {
        d.temperature = max(2700, min(9300, kelvin))
        persist(d)
        applyGamma(d)
    }

    func setInput(_ d: DisplayDevice, _ code: Int) {
        guard let ch = d.ddc else { return }
        let previous = d.inputCode
        d.inputCode = code
        var p = settings.profiles[d.id] ?? DisplayProfile(id: d.id)
        p.lastInput = code
        settings.profiles[d.id] = p
        _ = previous
        queue.async { _ = ch.set(VCP.inputSource, code) }
        save()
    }

    func reset(_ d: DisplayDevice) {
        setBrightness(d, 80); setContrast(d, 50); setTemperature(d, 6500)
    }

    private func persist(_ d: DisplayDevice) {
        var p = settings.profiles[d.id] ?? DisplayProfile(id: d.id)
        p.brightness = d.brightness; p.contrast = d.contrast; p.temperature = d.temperature
        settings.profiles[d.id] = p
        debounce("save") { [weak self] in
            DispatchQueue.main.async { self?.save() }
        }
    }

    private func debounce(_ key: String, delay: TimeInterval = 0.12, _ work: @escaping () -> Void) {
        pending[key]?.cancel()
        let item = DispatchWorkItem(block: work)
        pending[key] = item
        queue.asyncAfter(deadline: .now() + delay, execute: item)
    }

    // MARK: Gamma (colour temperature + software dimming)

    func applyAllGamma() { displays.forEach(applyGamma) }

    func applyGamma(_ d: DisplayDevice) {
        let rgb = Gamma.kelvinToRGB(Double(d.temperature))
        // Software brightness only when the hardware path is unavailable.
        let scale = d.mode == .software ? max(0.05, Double(d.brightness) / 100.0) : 1.0
        Gamma.apply(display: d.cgID, r: rgb.r * scale, g: rgb.g * scale, b: rgb.b * scale)
    }

    func restoreGamma() { CGDisplayRestoreColorSyncSettings() }

    // MARK: Presets / targets

    func targets(_ key: String) -> [DisplayDevice] {
        key == "__ALL__" ? displays : displays.filter { $0.id == key || $0.systemName == key }
    }

    func applyLevels(target: String, brightness: Int?, contrast: Int?, temperature: Int?) {
        for d in targets(target) {
            if let b = brightness { setBrightness(d, b) }
            if let c = contrast { setContrast(d, c) }
            if let t = temperature { setTemperature(d, t) }
        }
    }

    func apply(_ p: Preset) { applyLevels(target: p.target, brightness: p.brightness, contrast: p.contrast, temperature: p.temperature) }

    func flush() {
        // Let pending DDC writes finish (used by the CLI before exit).
        queue.sync {}
        Thread.sleep(forTimeInterval: 0.3)
        queue.sync {}
    }
}
