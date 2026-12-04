import AppKit
import SwiftUI

if CLI.run(Array(CommandLine.arguments.dropFirst())) { exit(0) }

final class AppDelegate: NSObject, NSApplicationDelegate {
    var statusItem: NSStatusItem!
    var popover = NSPopover()
    var manager: DisplayManager!
    var automation: Automation!

    func applicationDidFinishLaunching(_ n: Notification) {
        let settings = SettingsStore.load()
        L10n.current = settings.language
        manager = DisplayManager(settings: settings)
        manager.refresh()
        automation = Automation(manager: manager)
        automation.start()

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let b = statusItem.button {
            b.image = NSImage(systemSymbolName: "sun.max", accessibilityDescription: "Parla")
            b.action = #selector(toggle(_:))
            b.target = self
        }
        popover.behavior = .transient
        let host = NSHostingController(rootView: RootView(manager: manager))
        host.sizingOptions = .preferredContentSize
        popover.contentViewController = host
    }

    @objc func toggle(_ sender: Any?) {
        guard let b = statusItem.button else { return }
        if popover.isShown { popover.performClose(sender) } else {
            manager.refresh()
            popover.show(relativeTo: b.bounds, of: b, preferredEdge: .minY)
            popover.contentViewController?.view.window?.makeKey()
        }
    }

    func applicationWillTerminate(_ n: Notification) { manager.save(); manager.restoreGamma() }
}

let app = NSApplication.shared
app.setActivationPolicy(.accessory)
let delegate = AppDelegate()
app.delegate = delegate
app.run()
