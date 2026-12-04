import SwiftUI
import ServiceManagement

struct LevelRow: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let unit: String
    let onChange: (Int) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack {
                Text(title).font(.caption).foregroundStyle(.secondary)
                Spacer()
                Text("\(Int(value))\(unit)").font(.caption.monospacedDigit())
            }
            Slider(value: $value, in: range)
                .onChange(of: value) { onChange(Int($0)) }
        }
    }
}

struct DisplayCard: View {
    @ObservedObject var device: DisplayDevice
    @ObservedObject var manager: DisplayManager

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Image(systemName: device.isBuiltin ? "laptopcomputer" : "display")
                Text(manager.displayName(device)).font(.headline).lineLimit(1)
                Spacer()
                Text(badge).font(.caption2).padding(.horizontal, 6).padding(.vertical, 2)
                    .background(.quaternary, in: Capsule())
                Button { manager.reset(device) } label: { Image(systemName: "arrow.counterclockwise") }
                    .buttonStyle(.borderless).help(L10n.t("reset"))
            }
            LevelRow(title: L10n.t("brightness"), value: bind(\.brightness), range: 0...100, unit: "%") { manager.setBrightness(device, $0) }
            if device.mode == .ddc && device.hasContrast {
                LevelRow(title: L10n.t("contrast"), value: bind(\.contrast), range: 0...100, unit: "%") { manager.setContrast(device, $0) }
            }
            LevelRow(title: L10n.t("temperature"), value: bind(\.temperature), range: 2700...9300, unit: " K") { manager.setTemperature(device, $0) }
            if !device.supportedInputs.isEmpty && device.mode == .ddc {
                HStack(spacing: 4) {
                    Text(L10n.t("input")).font(.caption).foregroundStyle(.secondary)
                    Spacer()
                    Menu {
                        ForEach(knownInputs, id: \.code) { i in
                            Button(i.name + (device.inputCode == i.code ? "  ✓" : "")) { manager.setInput(device, i.code) }
                        }
                    } label: {
                        Text(knownInputs.first { $0.code == device.inputCode }?.name ?? "—")
                    }.menuStyle(.borderlessButton).fixedSize()
                }
            }
            if device.mode == .software && !device.isBuiltin {
                Text(L10n.t("noDdc")).font(.caption2).foregroundStyle(.secondary)
            }
        }
        .padding(10)
        .background(.quaternary.opacity(0.4), in: RoundedRectangle(cornerRadius: 10))
    }

    private var badge: String {
        switch device.mode {
        case .ddc: return L10n.t("ddc")
        case .builtin: return L10n.t("builtin")
        case .software: return L10n.t("software")
        }
    }

    private func bind(_ kp: ReferenceWritableKeyPath<DisplayDevice, Int>) -> Binding<Double> {
        Binding(get: { Double(device[keyPath: kp]) }, set: { device[keyPath: kp] = Int($0) })
    }
}

struct RootView: View {
    @ObservedObject var manager: DisplayManager
    @State private var lang: Lang = L10n.current
    @State private var launchAtLogin = SMAppService.mainApp.status == .enabled

    var body: some View {
        VStack(spacing: 10) {
            HStack {
                Text("Parla").font(.title3.bold())
                Spacer()
                Button { manager.refresh() } label: { Image(systemName: "arrow.clockwise") }
                    .buttonStyle(.borderless).help(L10n.t("refresh"))
            }
            ScrollView {
                VStack(spacing: 8) {
                    if manager.displays.isEmpty { Text(L10n.t("noDisplays")).foregroundStyle(.secondary) }
                    ForEach(manager.displays) { DisplayCard(device: $0, manager: manager) }
                }
            }.frame(maxHeight: 420)

            VStack(alignment: .leading, spacing: 4) {
                Text(L10n.t("presets")).font(.caption).foregroundStyle(.secondary)
                HStack {
                    ForEach(manager.settings.presets) { p in
                        Button(p.key == "custom" ? p.name : L10n.t(p.key)) { manager.apply(p) }
                    }
                }
            }.frame(maxWidth: .infinity, alignment: .leading)

            Divider()
            HStack {
                Picker("", selection: $lang) { Text("TR").tag(Lang.tr); Text("EN").tag(Lang.en) }
                    .pickerStyle(.segmented).frame(width: 90)
                    .onChange(of: lang) { v in
                        L10n.current = v; manager.settings.language = v; manager.save()
                        manager.objectWillChange.send()
                    }
                Toggle(L10n.t("launchAtLogin"), isOn: $launchAtLogin)
                    .toggleStyle(.checkbox).font(.caption)
                    .onChange(of: launchAtLogin) { on in
                        do { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() } } catch {}
                    }
                Spacer()
                Button(L10n.t("quit")) { NSApp.terminate(nil) }
            }
        }
        .padding(12)
        .frame(width: 340)
    }
}
