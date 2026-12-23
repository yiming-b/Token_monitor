import SwiftUI

enum UtilityPanel: String { case settings = "Settings", feedback = "Send feedback" }

enum MeterColors: String, Codable, CaseIterable {
    case automatic = "Match theme", ocean = "Ocean", meadow = "Meadow", berry = "Berry"

    func color(_ theme: Theme, weekly: Bool) -> Color {
        let pair: (Int, Int)
        switch self {
        case .automatic: return theme[weekly ? 4 : 3]
        case .ocean: pair = theme.dark ? (0x6cc5c9, 0x91adf4) : (0x21858d, 0x5077bb)
        case .meadow: pair = theme.dark ? (0xb1c88a, 0x75c8ad) : (0x769148, 0x34846b)
        case .berry: pair = theme.dark ? (0xe4a2ba, 0xb7a6ee) : (0xb65b83, 0x8867be)
        }
        let h = weekly ? pair.1 : pair.0
        return Color(red: Double(h >> 16)/255, green: Double(h >> 8 & 255)/255, blue: Double(h & 255)/255)
    }
}

struct WidgetSettings: View {
    @ObservedObject var model: Monitor
    @State private var theme: Theme
    @State private var colors: MeterColors
    @State private var transparency: Double
    @State private var twelveHour: Bool
    @State private var ninja: NinjaStyle
    @State private var updates: Bool
    @State private var manual: Bool
    @State private var interval: String

    init(model: Monitor) {
        self.model = model
        let prefs = model.prefs
        _theme = State(initialValue: prefs.theme)
        _colors = State(initialValue: prefs.meterColors ?? .automatic)
        _transparency = State(initialValue: Double(prefs.transparency ?? 15))
        _twelveHour = State(initialValue: prefs.twelveHour ?? false)
        _ninja = State(initialValue: prefs.ninjaStyle ?? NinjaStyle())
        _updates = State(initialValue: prefs.checkOnStartup ?? true)
        _manual = State(initialValue: prefs.seconds == 0)
        _interval = State(initialValue: String(prefs.interval))
    }

    private var appearance: Preferences {
        var prefs = model.prefs
        prefs.theme = theme
        prefs.meterColors = colors
        prefs.transparency = Int(transparency)
        prefs.twelveHour = twelveHour
        return prefs
    }

    private func save() {
        var prefs = appearance
        prefs.ninjaStyle = ninja
        prefs.checkOnStartup = updates
        prefs.autoSeconds = Int(interval) ?? prefs.interval
        prefs.seconds = manual ? 0 : Int(interval) ?? 60
        model.prefs = prefs
        model.utility = nil
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Appearance").font(.headline)
            Picker("Theme", selection: $theme) {
                ForEach(Theme.allCases, id: \.self) { Text($0.rawValue).tag($0) }
            }.pickerStyle(.segmented)
            HStack {
                Picker("Meter colors", selection: $colors) {
                    ForEach(MeterColors.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }
                ForEach([false, true], id: \.self) { weekly in
                    Capsule().fill(colors.color(theme, weekly: weekly)).frame(width: 34, height: 8)
                }
            }
            HStack {
                Slider(value: $transparency, in: 0...60, step: 5) { Text("Background transparency") }
                Text("\(Int(transparency))%").monospacedDigit().frame(width: 38)
            }
            Picker("Clock", selection: $twelveHour) {
                Text("24-hour").tag(false)
                Text("12-hour").tag(true)
            }.pickerStyle(.segmented)
            Divider()
            Toggle("Animate Ninja mode", isOn: $ninja.enabled)
            HStack {
                VStack(alignment: .leading) {
                    Picker("Outfit", selection: $ninja.outfit) {
                        ForEach(NinjaStyle.Outfit.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                    }
                    Picker("Scarf", selection: $ninja.scarf) {
                        ForEach(NinjaStyle.Scarf.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                    }
                }.disabled(!ninja.enabled)
                Image(nsImage: NinjaArt.preview(ninja)).resizable().scaledToFit()
                    .frame(width: 90, height: 70).opacity(ninja.enabled ? 1 : 0.45)
                    .accessibilityLabel("Ninja preview")
            }
            Divider()
            Text("Refresh").font(.headline)
            Picker("Refresh", selection: $manual) {
                Text("Manual").tag(true)
                Text("Automatic").tag(false)
            }.pickerStyle(.segmented).labelsHidden()
            HStack {
                TextField("Seconds", text: $interval).frame(width: 74)
                Text("seconds (1–3,600)")
            }
            Divider()
            Toggle("Check for updates on startup", isOn: $updates)
            Divider()
            HStack {
                Button("Reset appearance") { theme = .light; colors = .automatic; transparency = 15; twelveHour = false; ninja = NinjaStyle() }
                Spacer()
                Button("Cancel") { model.utility = nil }.keyboardShortcut(.cancelAction)
                Button("Save", action: save)
                    .disabled(!(1...3600).contains(Int(interval) ?? 0)).keyboardShortcut(.defaultAction)
            }
        }.padding(22).frame(width: 436)
        .onChange(of: theme) { _ in preview() }
        .onChange(of: colors) { _ in preview() }
        .onChange(of: transparency) { _ in preview() }
        .onChange(of: twelveHour) { _ in preview() }
    }

    private func preview() {
        if model.utility == .settings { model.appearancePreview = appearance }
    }
}

struct FeedbackPanel: View {
    @ObservedObject var model: Monitor
    @State private var copied = false
    private let email = "yiming.bian1217@gmail.com"
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Have a suggestion or found a bug?").font(.headline)
            Text("Send an email to")
            HStack {
                Text(verbatim: email).textSelection(.enabled)
                Spacer()
                Button(copied ? "Copied" : "Copy email") {
                    NSPasteboard.general.clearContents()
                    copied = NSPasteboard.general.setString(email, forType: .string)
                }
            }
            Divider()
            Text("Or leave a comment on a GitHub issue or open a new one. GitHub comments are public.")
                .fixedSize(horizontal: false, vertical: true)
            HStack {
                Link("Open GitHub Issues", destination: URL(string: "https://github.com/yiming-b/Token_monitor/issues")!)
                Spacer()
                Button("Done") { model.utility = nil }.keyboardShortcut(.defaultAction)
            }
        }.padding(22).frame(width: 398)
    }
}
