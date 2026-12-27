import SwiftUI

@MainActor @Observable
final class Log {
    static let shared = Log()
    var text = "log"
    func add(_ what: String) { text += " " + what }
}

struct Options {
    static func value(_ name: String) -> String? {
        ProcessInfo.processInfo.arguments.first { $0.hasPrefix("--\(name)=") }.map { String($0.dropFirst(name.count + 3)) }
    }
    static let way = value("way") ?? "now"
    static let container = value("container") ?? "scroll"
    static let pause = Int(value("pause") ?? "") ?? 100
    static let from = Double(value("from") ?? "") ?? 0
    static let step = Double(value("step") ?? "") ?? 1
    static let given = value("given") != "false"
}

@main
struct ProbeApp: App {
    var body: some Scene {
        WindowGroup {
            NavigationStack {
                PageView()
            }
            .overlay(alignment: .bottomLeading) {
                Text("•")
                    .font(.system(size: 6))
                    .accessibilityLabel("log")
                    .accessibilityValue(Log.shared.text)
                    .accessibilityIdentifier("log")
                    .allowsHitTesting(false)
            }
        }
    }
}

struct PageView: View {
    @State private var owner: String?
    // Later than the owner, where the way says so.
    @State private var canTurn = false
    @State private var a = 10
    @State private var b = 10
    @State private var turned = 0.0
    @FocusState private var receives: Bool
    @FocusState private var page: Bool
    @FocusState private var wheel: String?
    @FocusState private var rests: Bool
    @State private var isBlinking = false
    @State private var areGone = false
    @State private var wheelNumber = 0
    @State private var scrollNumber = 0
    @State private var restsHere = true
    @State private var canRest = true
    @State private var position = ScrollPosition()
    @State private var offset = 0.0
    @State private var range = 1.0
    @State private var tab = 0
    @Namespace private var scope
    @Environment(\.resetFocus) private var resetFocus

    var body: some View {
        ScrollViewReader { proxy in
            page(proxy)
        }
    }

    private func page(_ proxy: ScrollViewProxy) -> some View {
        container
            .modifier(Scope(scope: scope, page: $page))
            .overlay(alignment: .topLeading) {
                Color.clear
                    .frame(width: 1, height: 1)
                    .focusable(Options.way == "stays" ? true : canTurn)
                    .focused($receives)
                    .digitalCrownRotation($turned, from: 0, through: 50, by: 1, sensitivity: .medium)
                    .allowsHitTesting(false)
            }
            .onChange(of: receives) { Log.shared.add("receiver=\(receives)") }
            .onChange(of: rests) { Log.shared.add("rests=\(rests)") }
            .onChange(of: page) { Log.shared.add("page=\(page)") }
            .onChange(of: wheel) {
                Log.shared.add("wheel=\(wheel ?? "nil")")
                if Options.way == "wheels", wheel != nil, owner == nil {
                    wheel = nil
                }
            }
            .onChange(of: a) { Log.shared.add("A=\(a)") }
            .onChange(of: b) { Log.shared.add("B=\(b)") }
            .onChange(of: turned) { Log.shared.add("R=\(Int(turned))") }
            .task {
                guard Options.given else { return }
                try? await Task.sleep(for: .seconds(1))
                if Options.from > 0 {
                    Log.shared.add("range=\(Int(range))")
                    proxy.scrollTo("content", anchor: UnitPoint(x: 0.5, y: Options.from / range))
                    try? await Task.sleep(for: .seconds(1))
                }
                Log.shared.add("[give]")
                owner = "A"
                canTurn = true
                for _ in 0..<10 {
                    receives = true
                    try? await Task.sleep(for: .milliseconds(100))
                }
                try? await Task.sleep(for: .seconds(4))
                Log.shared.add("[take]")
                await take(proxy)
            }
    }

    private func take(_ proxy: ScrollViewProxy) async {
        owner = nil
        switch Options.way {
        case "unfocus":
            receives = false
            try? await Task.sleep(for: .milliseconds(300))
            canTurn = false
        case "reset":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            resetFocus(in: scope)
        case "resetFirst":
            resetFocus(in: scope)
            try? await Task.sleep(for: .milliseconds(300))
            canTurn = false
        case "restLeaves", "restGone":
            rests = true
            try? await Task.sleep(for: .milliseconds(300))
            canTurn = false
            if Options.way == "restGone" {
                restsHere = false
            } else {
                canRest = false
            }
        case "wheelId":
            canTurn = false
            wheelNumber += 1
        case "wheelIdLater":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            wheelNumber += 1
        case "wheelGone":
            areGone = true
            canTurn = false
            try? await Task.sleep(for: .milliseconds(Options.pause))
            areGone = false
        case "wheelGoneLater":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            areGone = true
            try? await Task.sleep(for: .milliseconds(Options.pause))
            areGone = false
        case "scrollId":
            canTurn = false
            scrollNumber += 1
        case "posNudge", "proxyNudge":
            canTurn = false
            let place = offset
            let near = place + (place >= range - 1 ? -Options.step : Options.step)
            Log.shared.add("at=\(Int(place))/\(Int(range))")
            for target in [near, place] {
                if Options.way == "posNudge" {
                    position.scrollTo(y: target)
                } else {
                    proxy.scrollTo("content", anchor: UnitPoint(x: 0.5, y: target / range))
                }
                if target == near, Options.pause > 0 {
                    try? await Task.sleep(for: .milliseconds(Options.pause))
                }
            }
            try? await Task.sleep(for: .milliseconds(500))
            Log.shared.add("then=\(offset)")
        case "posSame":
            canTurn = false
            position.scrollTo(y: offset)
        case "posSameLater":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            position.scrollTo(y: offset)
        case "posHalf":
            canTurn = false
            let y = offset
            try? await Task.sleep(for: .milliseconds(100))
            position.scrollTo(y: y + 0.5)
            try? await Task.sleep(for: .milliseconds(50))
            position.scrollTo(y: y)
        case "proxyVisible":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            proxy.scrollTo("B0")
        case "proxySame":
            canTurn = false
            proxy.scrollTo("content", anchor: UnitPoint(x: 0.5, y: offset / range))
        case "proxySameLater":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            proxy.scrollTo("content", anchor: UnitPoint(x: 0.5, y: offset / range))
        case "scrollTo":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            position.scrollTo(y: 40)
        case "rest":
            rests = true
            try? await Task.sleep(for: .milliseconds(300))
            canTurn = false
        case "blink", "blinkLater":
            if Options.way == "blinkLater" {
                canTurn = false
                try? await Task.sleep(for: .milliseconds(300))
            }
            isBlinking = true
            canTurn = false
            try? await Task.sleep(for: .milliseconds(Options.pause))
            isBlinking = false
        case "stays":
            receives = false
        case "page", "pageFocusable":
            page = true
            try? await Task.sleep(for: .milliseconds(300))
            canTurn = false
        case "pageLater":
            canTurn = false
            try? await Task.sleep(for: .milliseconds(300))
            page = true
        default:
            canTurn = false
        }
    }

    @ViewBuilder
    private var container: some View {
        switch Options.container {
        case "plain":
            VStack(spacing: 2) { rows }
        case "tabs":
            TabView(selection: $tab) {
                VStack(spacing: 2) { rows }.tag(0)
                Text("Second").tag(1)
                Text("Third").tag(2)
            }
            .tabViewStyle(.verticalPage)
            .onChange(of: tab) { Log.shared.add("tab=\(tab)") }
        case "tabsText":
            TabView(selection: $tab) {
                Text("First").tag(0)
                Text("Second").tag(1)
                Text("Third").tag(2)
            }
            .tabViewStyle(.verticalPage)
            .onChange(of: tab) { Log.shared.add("tab=\(tab)") }
        case "list":
            List { rows }.notesScrolling().modifier(PageFocus(page: $page))
        default:
            ScrollView { VStack(spacing: 2) { rows }.id("content") }
                .modifier(Position(position: $position))
                .onScrollGeometryChange(for: CGSize.self) { geometry in
                    CGSize(width: geometry.contentSize.height + geometry.contentInsets.top + geometry.contentInsets.bottom - geometry.containerSize.height,
                           height: geometry.contentOffset.y + geometry.contentInsets.top)
                } action: { _, new in
                    range = new.width
                    offset = new.height
                }
                .id(scrollNumber).notesScrolling().modifier(PageFocus(page: $page))
        }
    }

    @ViewBuilder
    private var rows: some View {
        if Options.way.hasPrefix("rest"), restsHere {
            Color.clear.frame(width: 1, height: 1).focusable(owner == nil && canRest).focused($rests)
        }
        Text("Page")
        if areGone {
            Color.clear.frame(height: 122)
        } else {
            Wheel(name: "A", value: $a, isOwner: owner == "A", wheel: $wheel).disabled(isBlinking).id("A\(wheelNumber)")
            Wheel(name: "B", value: $b, isOwner: owner == "B", wheel: $wheel).disabled(isBlinking).id("B\(wheelNumber)")
        }
        if Options.container != "plain", Options.container != "tabs" {
            ForEach(0..<30, id: \.self) { Text("Text \($0)") }
        }
    }
}

struct PageFocus: ViewModifier {
    let page: FocusState<Bool>.Binding

    @ViewBuilder
    func body(content: Content) -> some View {
        switch Options.way {
        case "page", "pageLater": content.focused(page)
        case "pageFocusable": content.focusable().focused(page)
        default: content
        }
    }
}

struct Wheel: View {
    let name: String
    let value: Binding<Int>
    let isOwner: Bool
    let wheel: FocusState<String?>.Binding

    var body: some View {
        Group {
            switch Options.way {
            case "wheels", "watched":
                picker.focusable(false).focused(wheel, equals: name)
            case "disabledFocus":
                picker.focusable(false, interactions: [])
            default:
                picker.focusable(false)
            }
        }
        .frame(height: 60)
        .overlay {
            if isOwner {
                RoundedRectangle(cornerRadius: 13).strokeBorder(.orange, lineWidth: 1.5)
            }
        }
    }

    private var picker: some View {
        Picker(name, selection: value) {
            ForEach(0..<20, id: \.self) { Text("\(name) \($0)") }
        }
        .pickerStyle(.wheel)
        .labelsHidden()
    }
}

extension View {
    func notesScrolling() -> some View {
        onScrollGeometryChange(for: Int.self) { geometry in
            Int((geometry.contentOffset.y + geometry.contentInsets.top) / 10) * 10
        } action: { _, y in
            Log.shared.add("y=\(y)")
        }
    }
}

struct Scope: ViewModifier {
    let scope: Namespace.ID
    let page: FocusState<Bool>.Binding

    @ViewBuilder
    func body(content: Content) -> some View {
        switch Options.way {
        case "reset", "resetFirst": content.focusScope(scope)
        case "default": content.focused(page).defaultFocus(page, true, priority: .userInitiated)
        default: content
        }
    }
}

struct Position: ViewModifier {
    let position: Binding<ScrollPosition>

    @ViewBuilder
    func body(content: Content) -> some View {
        if Options.way.hasPrefix("pos") {
            content.scrollPosition(position)
        } else {
            content
        }
    }
}
