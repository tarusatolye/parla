import SwiftUI
import ServiceManagement

private struct HeightKey: PreferenceKey {
    static var defaultValue: CGFloat = 0
    static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) { value = max(value, nextValue()) }
}

/// Slider with a title and live value; `onChange` fires only for user-driven changes.
struct LevelRow: View {
    let title: String
    let icon: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let unit: String
    let onChange: (Int) -> Void

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: icon).frame(width: 16).foregroundStyle(.secondary)
            Slider(value: Binding(get: { value }, set: { value = $0; onChange(Int($0)) }), in: range)
            Text("\(Int(value))\(unit)").font(.caption.monospacedDigit())
                .frame(width: unit.count > 1 ? 54 : 38, alignment: .trailing)
        }
        .help(title)
    }
}

struct MasterCard: View {
    @ObservedObject var manager: DisplayManager
    @State private var brightness: Double = 50
    @State private var temperature: Double = 6500

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Image(systemName: "rectangle.on.rectangle").foregroundStyle(.secondary)
                Text(L10n.t("allDisplays")).font(.headline)
                Spacer()
                Text("\(manager.displays.count)").font(.caption).foregroundStyle(.secondary)
            }
            LevelRow(title: L10n.t("brightness"), icon: "sun.max", value: $brightness, range: 0...100, unit: "%") { v in
                manager.displays.forEach { manager.setBrightness($0, v) }
            }
            LevelRow(title: L10n.t("temperature"), icon: "thermometer.medium", value: $temperature, range: 2700...9300, unit: " K") { v in
                manager.displays.forEach { manager.setTemperature($0, v) }
            }
        }
        .padding(10)
        .background(Color.accentColor.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
        .onAppear { sync() }
        .onReceive(manager.objectWillChange) { _ in DispatchQueue.main.async { sync() } }
    }

    private func sync() {
        guard !manager.displays.isEmpty else { return }
        brightness = Double(manager.displays.map(\.brightness).reduce(0, +)) / Double(manager.displays.count)
        temperature = Double(manager.displays.map(\.temperature).reduce(0, +)) / Double(manager.displays.count)
    }
}

struct DisplayRow: View {
    @ObservedObject var device: DisplayDevice
    @ObservedObject var manager: DisplayManager
    @State private var expanded = false

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 6) {
                Image(systemName: device.isBuiltin ? "laptopcomputer" : "display").foregroundStyle(.secondary)
                Text(manager.displayName(device)).font(.subheadline.weight(.medium)).lineLimit(1)
                Text(badge).font(.system(size: 9)).padding(.horizontal, 5).padding(.vertical, 1)
                    .background(.quaternary, in: Capsule())
                Spacer()
                Button { withAnimation(.easeInOut(duration: 0.15)) { expanded.toggle() } } label: {
                    Image(systemName: expanded ? "chevron.up" : "chevron.down")
                }.buttonStyle(.borderless)
            }
            LevelRow(title: L10n.t("brightness"), icon: "sun.max", value: bind(\.brightness), range: 0...100, unit: "%") { manager.setBrightness(device, $0) }

            if expanded {
                if device.mode == .ddc && device.hasContrast {
                    LevelRow(title: L10n.t("contrast"), icon: "circle.lefthalf.filled", value: bind(\.contrast), range: 0...100, unit: "%") { manager.setContrast(device, $0) }
                }
                LevelRow(title: L10n.t("temperature"), icon: "thermometer.medium", value: bind(\.temperature), range: 2700...9300, unit: " K") { manager.setTemperature(device, $0) }
                HStack {
                    if device.mode == .ddc {
                        Menu {
                            ForEach(knownInputs, id: \.code) { i in
                                Button(i.name + (device.inputCode == i.code ? "  ✓" : "")) { manager.setInput(device, i.code) }
                            }
                        } label: {
                            Label(knownInputs.first { $0.code == device.inputCode }?.name ?? L10n.t("input"), systemImage: "cable.connector")
                        }.menuStyle(.borderlessButton).fixedSize()
                    }
                    Spacer()
                    Button(L10n.t("reset")) { manager.reset(device) }.buttonStyle(.borderless).font(.caption)
                }
                if device.mode == .software && !device.isBuiltin {
                    Text(L10n.t("noDdc")).font(.caption2).foregroundStyle(.secondary)
                }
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
    @State private var listHeight: CGFloat = 200

    var body: some View {
        VStack(spacing: 10) {
            HStack {
                Text("Parla").font(.title3.bold())
                Spacer()
                Button { manager.refresh() } label: { Image(systemName: "arrow.clockwise") }
                    .buttonStyle(.borderless).help(L10n.t("refresh"))
                Menu {
                    Picker(L10n.t("language"), selection: $lang) {
                        Text("Türkçe").tag(Lang.tr); Text("English").tag(Lang.en)
                    }
                    Toggle(L10n.t("launchAtLogin"), isOn: $launchAtLogin)
                    Divider()
                    Button(L10n.t("quit")) { NSApp.terminate(nil) }
                } label: { Image(systemName: "gearshape") }
                    .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
                    .help(L10n.t("settings"))
                    .onChange(of: lang) { v in
                        L10n.current = v; manager.settings.language = v; manager.save()
                        manager.objectWillChange.send()
                    }
                    .onChange(of: launchAtLogin) { on in
                        do { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() } } catch {}
                    }
            }

            if manager.displays.isEmpty {
                Text(L10n.t("noDisplays")).foregroundStyle(.secondary).padding(.vertical, 20)
            } else {
                if manager.displays.count > 1 { MasterCard(manager: manager) }
                ScrollView(.vertical, showsIndicators: false) {
                    VStack(spacing: 8) {
                        ForEach(manager.displays) { DisplayRow(device: $0, manager: manager) }
                    }
                    .background(GeometryReader { Color.clear.preference(key: HeightKey.self, value: $0.size.height) })
                }
                .frame(height: min(max(listHeight, 60), 360))
                .onPreferenceChange(HeightKey.self) { listHeight = $0 }
            }

            HStack(spacing: 6) {
                ForEach(manager.settings.presets) { p in
                    Button(p.key == "custom" ? p.name : L10n.t(p.key)) { manager.apply(p) }
                        .controlSize(.small).lineLimit(1)
                }
                Spacer(minLength: 0)
            }
        }
        .padding(14)
        .frame(width: 360)
        .fixedSize(horizontal: false, vertical: true)
    }
}
