import AppKit
import Foundation

/// Schedules (time of day) and per-app rules.
final class Automation {
    private let manager: DisplayManager
    private var timer: Timer?
    private var lastFired: [String: String] = [:]   // schedule id → "yyyy-MM-dd HH:mm"
    private var lastApp: String?

    init(manager: DisplayManager) { self.manager = manager }

    func start() {
        timer = Timer.scheduledTimer(withTimeInterval: 20, repeats: true) { [weak self] _ in self?.tick() }
        NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
        ) { [weak self] note in
            let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
            self?.appChanged(app?.bundleIdentifier)
        }
        NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didWakeNotification, object: nil, queue: .main
        ) { [weak self] _ in
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { self?.manager.refresh(readHardware: false) }
        }
        NotificationCenter.default.addObserver(
            forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
        ) { [weak self] _ in self?.manager.refresh(readHardware: false) }
    }

    private func tick() {
        let now = Date()
        let f = DateFormatter(); f.dateFormat = "HH:mm"
        let day = DateFormatter(); day.dateFormat = "yyyy-MM-dd"
        let hhmm = f.string(from: now), stamp = day.string(from: now) + " " + hhmm
        for s in manager.settings.schedules where s.enabled && s.time == hhmm && lastFired[s.id] != stamp {
            lastFired[s.id] = stamp
            manager.applyLevels(target: s.target, brightness: s.brightness, contrast: s.contrast, temperature: s.temperature)
        }
    }

    private func appChanged(_ bundle: String?) {
        guard let bundle, bundle != lastApp else { return }
        lastApp = bundle
        for r in manager.settings.appRules where r.enabled && r.bundleId == bundle {
            manager.applyLevels(target: r.target, brightness: r.brightness, contrast: r.contrast, temperature: r.temperature)
        }
    }
}
