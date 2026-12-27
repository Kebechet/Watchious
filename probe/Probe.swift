import SwiftUI

@MainActor @Observable
final class Log {
    static let shared = Log()
    var text = "log"

    func add(_ what: String) {
        text += " " + what
    }
}

struct Options {
    static func value(_ name: String) -> String? {
        ProcessInfo.processInfo.arguments.first { $0.hasPrefix("--\(name)=") }.map { String($0.dropFirst(name.count + 3)) }
    }

    static let mode = value("mode") ?? "task"
    static let container = value("container") ?? "list"
    static let isPushed = value("pushed") != "false"
    static let isSingle = value("single") == "true"
    static let control = value("control") ?? "crown"
    static let page = value("page") ?? "crown"
    static let isWrapping = value("wrap") == "true"
    static let isGrowing = value("growing") == "true"
    static let design = value("design") ?? "rows"
    static let isEdit = value("interactions") == "edit"
    static let isPushedByLink = value("push") == "link"
    static let hasNative = value("native") == "true"
    static let native = value("nf") ?? "none"
    static let first = value("first") == "nil" ? nil : value("first") ?? "H"
    static var interactions: FocusInteractions { isEdit ? .edit : .automatic }
    static var sensitivity: DigitalCrownRotationalSensitivity? {
        switch value("sens") {
        case "high": .high
        case "medium": .medium
        case "low": .low
        default: nil
        }
    }
}

@main
struct ProbeApp: App {
    var body: some Scene {
        WindowGroup {
            RootView()
        }
    }
}

struct RootView: View {
    @State private var path: [Int] = []

    var body: some View {
        NavigationStack(path: $path) {
            Group {
                if Options.isPushed {
                    List {
                        Text("Home")
                        NavigationLink("Open", value: 1)
                    }
                } else {
                    PageView()
                }
            }
            .navigationDestination(for: Int.self) { number in
                if number == 1 {
                    PageView()
                } else {
                    List {
                        ForEach(0..<20, id: \.self) { Text("Next \($0)") }
                    }
                    .navigationTitle("Next")
                }
            }
        }
        .overlay(alignment: .bottomLeading) {
            LogView()
        }
        .onAppear {
            if Options.isPushed && !Options.isPushedByLink {
                path = [1]
            }
        }
    }
}

struct LogView: View {
    var body: some View {
        Text("•")
            .font(.system(size: 6))
            .accessibilityLabel("log")
            .accessibilityValue(Log.shared.text)
            .accessibilityIdentifier("log")
            .allowsHitTesting(false)
    }
}

struct PageView: View {
    var body: some View {
        if Options.page == "pickers" {
            PickersPage()
        } else if Options.design != "rows" {
            OwnerPage()
        } else {
            CrownPage()
        }
    }
}

struct CrownPage: View {
    @State private var isWanted = true
    @FocusState private var focused: String?
    @Namespace private var scope

    var body: some View {
        container
            .navigationTitle("Page")
            .onChange(of: focused) { _, name in
                Log.shared.add("page=\(name ?? "nil")")
            }
            .onChange(of: isWanted) { _, isWanted in
                if Options.mode.hasPrefix("page") {
                    focused = isWanted ? "H" : nil
                }
            }
            .modifier(PageMode(focused: $focused, scope: scope))
    }

    @ViewBuilder
    private var container: some View {
        if Options.container == "list" {
            List {
                rows
            }
            .environment(\.defaultMinListRowHeight, 18)
            .notesScrolling()
        } else {
            ScrollView {
                VStack(spacing: 2) {
                    rows
                }
            }
            .notesScrolling()
        }
    }

    @ViewBuilder
    private var rows: some View {
        Group {
            if Options.isGrowing {
                Text("First " + Log.shared.text)
            } else {
                Text("First")
            }
            Crowned(name: "H", sensitivity: .high, isWanted: isWanted, focused: $focused, scope: scope)
            if !Options.isSingle {
                Crowned(name: "M", sensitivity: .medium, isWanted: false, focused: $focused, scope: scope)
                Crowned(name: "L", sensitivity: .low, isWanted: false, focused: $focused, scope: scope)
            }
            Button("Off") { isWanted = false }
            Button("On") { isWanted = true }
            NavigationLink("Go", value: 2)
            ForEach(0..<30, id: \.self) { Text("Text \($0)") }
        }
        .font(.system(size: 11))
        .frame(minHeight: 16)
        .listRowInsets(EdgeInsets(top: 0, leading: 6, bottom: 0, trailing: 6))
    }
}

struct PageMode: ViewModifier {
    let focused: FocusState<String?>.Binding
    let scope: Namespace.ID

    @ViewBuilder
    func body(content: Content) -> some View {
        switch Options.mode {
        case "pageDefault":
            content.defaultFocus(focused, "H")
        case "pageDefaultUser":
            content.defaultFocus(focused, "H", priority: .userInitiated)
        case "pageAppear":
            content.onAppear { focused.wrappedValue = "H" }
        case "pageTask":
            content.task { focused.wrappedValue = "H" }
        case "pageDelay":
            content.task {
                try? await Task.sleep(for: .milliseconds(700))
                focused.wrappedValue = "H"
            }
        case "prefers":
            content.focusScope(scope)
        default:
            content
        }
    }
}

// Says what really has the focus, whatever a FocusState says.
struct Truth: ViewModifier {
    let name: String
    @Environment(\.isFocused) private var isFocused

    func body(content: Content) -> some View {
        content.onChange(of: isFocused, initial: true) { old, new in
            if old != new || new {
                Log.shared.add(name + (new ? "^" : "v"))
            }
        }
    }
}

struct Crowned: View {
    let name: String
    let sensitivity: DigitalCrownRotationalSensitivity
    let isWanted: Bool
    let focused: FocusState<String?>.Binding
    let scope: Namespace.ID
    @State private var value: Double = Options.isWrapping ? 5 : 500

    var body: some View {
        control
            .modifier(ControlMode(name: name, isWanted: isWanted, focused: focused, scope: scope))
            .onChange(of: Int(value.rounded())) { _, value in
                Log.shared.add("\(name)\(value)")
            }
    }

    @ViewBuilder
    private var control: some View {
        switch name == "H" ? Options.control : "crown" {
        case "wheel":
            Picker("Wheel", selection: Binding(get: { Int(value.rounded()) }, set: { value = Double($0) })) {
                ForEach(480..<520, id: \.self) { Text("\($0)").tag($0) }
            }
            .pickerStyle(.wheel)
            .labelsHidden()
            .frame(height: 50)
        case "slider":
            Slider(value: $value, in: 490...510, step: 1)
        case "stepper":
            Stepper(value: $value, in: 0...1000, step: 1) { Text("\(Int(value))") }
        default:
            Text("\(name) \(Int(value.rounded()))")
                .modifier(Truth(name: name))
                .frame(maxWidth: .infinity)
                .focusable(true, interactions: Options.interactions)
                .digitalCrownRotation(
                    $value, from: 0, through: Options.isWrapping ? 9 : 1000, by: 1, sensitivity: Options.sensitivity ?? sensitivity,
                    isContinuous: Options.isWrapping, isHapticFeedbackEnabled: true)
        }
    }
}

struct ControlMode: ViewModifier {
    let name: String
    let isWanted: Bool
    let focused: FocusState<String?>.Binding
    let scope: Namespace.ID
    @FocusState private var own: Bool
    @State private var isKnown = false

    @ViewBuilder
    func body(content: Content) -> some View {
        if Options.mode.hasPrefix("page") {
            content.focused(focused, equals: name)
        } else if Options.mode == "plain" {
            content
        } else {
            let watched = content
                .focused($own)
                .onChange(of: own) { _, own in
                    Log.shared.add(name + (own ? "+" : "-"))
                }
            switch Options.mode {
            case "task":
                watched
                    .onChange(of: own, initial: true) { _, own in
                        isKnown = own
                    }
                    .task(id: isWanted) {
                        Log.shared.add(name + "t")
                        if isWanted != isKnown {
                            isKnown = isWanted
                            own = isWanted
                        }
                    }
            case "appear":
                watched
                    .onAppear {
                        Log.shared.add(name + "a")
                        if isWanted { own = true }
                    }
                    .onChange(of: isWanted) { own = isWanted }
            case "delay1", "delay4", "delay7", "delay12":
                watched
                    .task {
                        Log.shared.add(name + "t")
                        if isWanted {
                            try? await Task.sleep(for: .milliseconds(Int(Options.mode.dropFirst(5))! * 100))
                            own = true
                        }
                    }
                    .onChange(of: isWanted) { own = isWanted }
            case "retry":
                watched
                    .task(id: isWanted) {
                        if isWanted {
                            await take($own, name)
                        } else if name == "H" {
                            own = false
                        }
                    }
            case "again":
                watched
                    .task {
                        Log.shared.add(name + "t")
                        if isWanted {
                            own = true
                            try? await Task.sleep(for: .milliseconds(700))
                            Log.shared.add("still=\(own)")
                            own = false
                            try? await Task.sleep(for: .milliseconds(50))
                            own = true
                        }
                    }
                    .onChange(of: isWanted) { own = isWanted }
            case "default":
                if isWanted || name == "H" {
                    watched
                        .defaultFocus($own, true)
                        .onChange(of: isWanted) { own = isWanted }
                } else {
                    watched
                }
            case "prefers":
                watched
                    .prefersDefaultFocus(name == "H", in: scope)
                    .onChange(of: isWanted) { own = isWanted }
            default:
                watched
            }
        }
    }
}

struct PickersPage: View {
    @State private var first = 0
    @State private var second = 0
    @State private var third = 0
    private let names = ["Kilometers", "Miles", "Feet"]

    var body: some View {
        ScrollView {
            VStack {
                picker("AA", $first)
                    .background(Color.yellow, in: Capsule())
                picker("BB", $second)
                    .buttonStyle(.bordered)
                    .tint(.clear)
                    .background(Color.yellow, in: Capsule())
                picker("DD", $third)
                    .buttonStyle(RowStyle())
                    .background(Color.yellow, in: Capsule())
            }
        }
    }

    private func picker(_ title: String, _ selection: Binding<Int>) -> some View {
        Picker(selection: selection) {
            ForEach(names.indices, id: \.self) { Text(names[$0]).tag($0) }
        } label: {
            Text(title).foregroundStyle(.black)
        } currentValueLabel: {
            Text(names[selection.wrappedValue]).foregroundStyle(.black.opacity(0.6))
        }
        .pickerStyle(.navigationLink)
    }
}

struct RowStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 12)
            .padding(.vertical, 8)
            .opacity(configuration.isPressed ? 0.6 : 1)
    }
}

// Until it has really arrived: SwiftUI takes the focus away again from what can't have it yet.
@MainActor
func take(_ focus: FocusState<Bool>.Binding, _ name: String) async {
    for turn in 0..<40 {
        if focus.wrappedValue && turn > 0 {
            Log.shared.add("\(name)took\(turn)")
            return
        }
        focus.wrappedValue = true
        try? await Task.sleep(for: .milliseconds(100))
        if Task.isCancelled { return }
    }
    Log.shared.add("\(name)gaveup")
}

extension View {
    func notesScrolling() -> some View {
        onScrollGeometryChange(for: Int.self) { Int(($0.contentOffset.y / 30).rounded()) } action: { _, y in
            Log.shared.add("y\(y)")
        }
    }
}

// The page knows who has the crown, whatever SwiftUI says.
struct OwnerPage: View {
    @State private var owner: String? = Options.first
    @State private var values: [String: Double] = ["H": Options.isWrapping ? 5 : 500, "M": 500, "L": 500, "S": 500, "W": 500]
    @FocusState private var receiver: Bool

    var body: some View {
        withReceiver
            .navigationTitle("Page")
            .onChange(of: owner) { _, owner in
                Log.shared.add("owner=\(owner ?? "nil")")
            }
            .onChange(of: values) { old, new in
                for (name, value) in new where Int(old[name]!.rounded()) != Int(value.rounded()) {
                    Log.shared.add("\(name)\(Int(value.rounded()))")
                }
            }
    }

    @ViewBuilder
    private var withReceiver: some View {
        switch Options.design {
        case "overlay":
            container.overlay(alignment: .topLeading) { receiving }
        case "background":
            container.background(alignment: .topLeading) { receiving }
        default:
            container
        }
    }

    private var isReceiving: Bool {
        owner != nil && !(Options.native == "turn" && ["S", "W"].contains(owner))
    }

    private var receiving: some View {
        Color.clear
            .frame(width: 1, height: 1)
            .focusable(isReceiving, interactions: Options.interactions)
            .focused($receiver)
            .digitalCrownRotation(
                Binding(get: { values[owner ?? "H"]! }, set: { if let owner { values[owner] = $0 } }),
                from: 0, through: Options.isWrapping ? 9 : 1000, by: 1, sensitivity: sensitivity(of: owner),
                isContinuous: Options.isWrapping, isHapticFeedbackEnabled: true)
            .onChange(of: receiver) { _, has in Log.shared.add(has ? "R+" : "R-") }
            .task(id: owner) {
                if !isReceiving {
                    receiver = false
                } else {
                    await take($receiver, "R")
                }
            }
    }

    // A native one that the user changed has the crown from then on.
    private func value(of name: String) -> Binding<Double> {
        Binding(get: { values[name]! }, set: { values[name] = $0; owner = name })
    }

    private func sensitivity(of owner: String?) -> DigitalCrownRotationalSensitivity {
        Options.sensitivity ?? (owner == "M" ? .medium : owner == "L" ? .low : .high)
    }

    @ViewBuilder
    private var container: some View {
        if Options.container == "list" {
            List { rows }
                .environment(\.defaultMinListRowHeight, 18)
                .notesScrolling()
        } else {
            ScrollView { VStack(spacing: 2) { rows } }
                .notesScrolling()
        }
    }

    @ViewBuilder
    private var rows: some View {
        Group {
            Text("First")
            crowned("H")
            if Options.hasNative {
                Slider(value: value(of: "S"), in: 490...510, step: 1)
                    .modifier(NativeFocus(name: "S", isOwner: owner == "S"))
                Picker("Wheel", selection: Binding(get: { Int(values["W"]!.rounded()) }, set: { value(of: "W").wrappedValue = Double($0) })) {
                    ForEach(480..<520, id: \.self) { Text("\($0)").tag($0) }
                }
                .pickerStyle(.wheel)
                .labelsHidden()
                .frame(height: 40)
                .modifier(NativeFocus(name: "W", isOwner: owner == "W"))
                .simultaneousGesture(TapGesture().onEnded { owner = "W" })
            }
            if !Options.isSingle {
                crowned("M")
                crowned("L")
            }
            Button("Off") { owner = nil }
            Button("On") { owner = "H" }
            NavigationLink("Go", value: 2)
            ForEach(0..<30, id: \.self) { Text("Text \($0)") }
        }
        .font(.system(size: 11))
        .frame(minHeight: 16)
        .listRowInsets(EdgeInsets(top: 0, leading: 6, bottom: 0, trailing: 6))
    }

    @ViewBuilder
    private func crowned(_ name: String) -> some View {
        let text = Text("\(name) \(Int(values[name]!.rounded()))")
            .frame(maxWidth: .infinity)
            .contentShape(Rectangle())
        if Options.design == "owner" {
            text.modifier(OwnFocus(
                name: name, isOwner: owner == name, sensitivity: sensitivity(of: name),
                value: Binding(get: { values[name]! }, set: { values[name] = $0 })))
                .simultaneousGesture(TapGesture().onEnded { owner = name })
        } else {
            text.simultaneousGesture(TapGesture().onEnded { owner = name })
        }
    }
}

// SwiftUI's own controls beside the receiver.
struct NativeFocus: ViewModifier {
    let name: String
    let isOwner: Bool
    @FocusState private var own: Bool

    @ViewBuilder
    func body(content: Content) -> some View {
        switch Options.native {
        case "off":
            content.focusable(false)
        case "turn":
            content
                .focusable(isOwner)
                .focused($own)
                .onChange(of: own) { _, own in Log.shared.add(name + (own ? "+" : "-")) }
                .task(id: isOwner) {
                    if isOwner { await take($own, name) }
                }
        case "watch":
            content
                .focused($own)
                .onChange(of: own) { _, own in Log.shared.add(name + (own ? "+" : "-")) }
                .task(id: isOwner) {
                    if isOwner { await take($own, name) }
                }
        case "disabled":
            content.focusEffectDisabled().focusable(false)
        default:
            content
        }
    }
}

// Only the one that has the crown can have the focus.
struct OwnFocus: ViewModifier {
    let name: String
    let isOwner: Bool
    let sensitivity: DigitalCrownRotationalSensitivity
    let value: Binding<Double>
    @FocusState private var own: Bool

    func body(content: Content) -> some View {
        content
            .focusable(isOwner, interactions: Options.interactions)
            .focused($own)
            .digitalCrownRotation(
                value, from: 0, through: Options.isWrapping ? 9 : 1000, by: 1, sensitivity: sensitivity,
                isContinuous: Options.isWrapping, isHapticFeedbackEnabled: true)
            .onChange(of: own) { _, own in Log.shared.add(name + (own ? "+" : "-")) }
            .task(id: isOwner) {
                if isOwner { await take($own, name) }
            }
    }
}
