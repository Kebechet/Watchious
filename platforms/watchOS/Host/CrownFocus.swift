import OSLog
import SwiftUI

let zzVariant = ProcessInfo.processInfo.environment["CROWN_VARIANT"] ?? "all"
func zz(_ text: String) {
    Logger(subsystem: "zz", category: "zz").notice("ZZ \(zzVariant, privacy: .public) \(text, privacy: .public)")
}

// What the crown turns on a page or a tab: one of its controls (FocusableView.cs), or else the page, which scrolls.
//
// SwiftUI gives the crown to the view that has the focus. In a List with several of them it moves the focus back and forth between two
// controls without end once the app sets it, on a pushed page it gives it to none, and its own Slider and wheel take it from the others.
// So here no control can have the focus, but only one invisible view over the page (CrownReceiver): it turns the value of the control
// that the user touched last, or that C# gave the crown to.
@MainActor
@Observable
final class PageCrown {
    // The control that has the crown.
    private(set) var owner: UiNode?
    // Changes when the receiver has to take the focus again.
    private(set) var request = 0
    // A sheet that a control opened by itself (DatePickers.swift) is over the page.
    var isCovered = false
    // Its content is too high for the screen, so the page scrolls without a ScrollView of the app's.
    @ObservationIgnored var isTooHigh = false {
        didSet {
            // SwiftUI's ScrollView takes the focus as it comes, without the user.
            zz("isTooHigh \(isTooHigh)")
            if zzVariant != "none", isTooHigh, !oldValue, owner != nil {
                takeAgain()
                scrolledBefore = 0
            }
        }
    }
    // How far a page that is too high has scrolled down.
    @ObservationIgnored var scrolled: CGFloat = 0
    // When the control got the crown.
    @ObservationIgnored private var scrolledBefore: CGFloat = 0
    // No dialog, no other page or tab and not the watch face is over it.
    @ObservationIgnored var isOnTop = false

    private var controls: [UInt32: CrownControl] = [:]
    @ObservationIgnored private let page: UiNode
    @ObservationIgnored private let store: WatchiousStore
    // What C# knows, from its own attribute or from the last event. An answer to an event doesn't move the crown.
    @ObservationIgnored private var known: [UInt32: Bool] = [:]
    @ObservationIgnored private var wanted: [UInt32: Bool] = [:]
    // The user or C# has decided about the crown.
    @ObservationIgnored private var isDecided = false
    @ObservationIgnored private var isChoosing = false
    @ObservationIgnored private var losses = 0
    @ObservationIgnored private var loss: Task<Void, Never>?

    init(page: UiNode, store: WatchiousStore) {
        self.page = page
        self.store = store
    }

    // A List, a ScrollView or tabs above each other turn with the crown until a control gets it.
    private var hasScrolling: Bool {
        page.fillsPage || page.isVerticalTab
    }

    var scrolls: Bool {
        hasScrolling || isTooHigh
    }

    // Of the owner, while it can be turned.
    var control: CrownControl? {
        owner.flatMap { controls[$0.id] }.flatMap { $0.isEnabled ? $0 : nil }
    }

    func add(_ control: CrownControl, of node: UiNode) {
        controls[node.id] = control
        chooseFirst()
    }

    func remove(_ node: UiNode) {
        // A row that is scrolled off the screen, or on a page under another one, comes back.
        guard page.first(where: { $0 === node }) == nil else {
            return
        }
        controls[node.id] = nil
        if owner === node {
            owner = nil
            isDecided = false
            chooseFirst()
        }
    }

    func give(to node: UiNode) {
        isDecided = true
        guard controls[node.id]?.isEnabled != false else {
            return
        }
        // Also to the one that has it: a touch on a control may have taken the focus from the receiver.
        takeAgain()
        scrolledBefore = scrolled
        if let owner, owner !== node {
            tell(owner, false)
        }
        owner = node
        tell(node, true)
    }

    func takeAway() {
        isDecided = true
        if let owner {
            self.owner = nil
            tell(owner, false)
        }
    }

    func follow(_ isWanted: Bool, of node: UiNode) {
        guard wanted.updateValue(isWanted, forKey: node.id) != isWanted, isWanted != known[node.id, default: false] else {
            return
        }
        known[node.id] = isWanted
        if isWanted {
            give(to: node)
        } else if owner === node {
            takeAway()
        }
    }

    // A finger that scrolls the page takes the focus from the receiver. So does a touch on another control, but that gives this one the
    // crown when the finger leaves it.
    func noticeFocus(_ isFocused: Bool) {
        zz("focused \(isFocused) owner \(owner != nil)")
        loss?.cancel()
        loss = nil
        guard !isFocused, let owner else {
            return
        }
        let request = request
        loss = Task {
            try? await Task.sleep(for: .milliseconds(500))
            if !Task.isCancelled, isOnTop, control != nil, self.owner === owner, self.request == request {
                lose()
            }
        }
    }

    private func takeAgain() {
        losses = 0
        request += 1
    }

    private func lose() {
        // A ScrollView that came with new content may take the focus only after a while: then the page hasn't moved.
        zz("lose, scrolled \(scrolled) before \(scrolledBefore)")
        if hasScrolling || isTooHigh && (zzVariant != "all" || abs(scrolled - scrolledBefore) > 2) {
            takeAway()
        } else if losses < 3 {
            losses += 1
            request += 1
        }
    }

    // Where nothing else wants the crown, the first one has it from the start. They come in any order.
    private func chooseFirst() {
        guard !hasScrolling, !isDecided, !isChoosing else {
            return
        }
        isChoosing = true
        Task {
            try? await Task.sleep(for: .milliseconds(50))
            isChoosing = false
            if !isDecided, let first = page.first(where: { controls[$0.id]?.isEnabled == true }) {
                give(to: first)
            }
        }
    }

    private func tell(_ node: UiNode, _ isFocused: Bool) {
        guard isFocused != known[node.id, default: false], let eventHandlerId = node.eventHandlerId("focuschanged") else {
            return
        }
        known[node.id] = isFocused
        store.dispatch(eventHandlerId, "focuschanged", value: String(isFocused))
    }
}

// How the crown turns a control.
struct CrownControl {
    let value: Binding<Double>
    let settings: CrownSettings
    let isEnabled: Bool
}

struct CrownSettings: Equatable {
    let range: SteppedRange
    // A whole turn is about 76, 12 or 4 steps.
    var sensitivity = DigitalCrownRotationalSensitivity.medium
    var isContinuous = false
    var isHapticFeedbackEnabled = true
}

private struct PageCrownKey: EnvironmentKey {
    static let defaultValue: PageCrown? = nil
}

private struct IsShownTabKey: EnvironmentKey {
    static let defaultValue = true
}

extension EnvironmentValues {
    var pageCrown: PageCrown? {
        get { self[PageCrownKey.self] }
        set { self[PageCrownKey.self] = newValue }
    }

    // False on the tabs of a TabView beside the one on the screen.
    var watchiousIsShownTab: Bool {
        get { self[IsShownTabKey.self] }
        set { self[IsShownTabKey.self] = newValue }
    }
}

// Around a control that the crown turns.
struct CrownFocus: ViewModifier {
    let node: UiNode
    let value: Binding<Double>
    let settings: CrownSettings
    // SwiftUI's Slider and Stepper tell only about a new value.
    var isTakenWithTouch = true
    @Environment(\.pageCrown) private var crown
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.redactionReasons) private var redactionReasons

    private var canBeTurned: Bool {
        isEnabled && !redactionReasons.contains(.placeholder)
    }

    func body(content: Content) -> some View {
        content
            .focusable(false)
            .simultaneousGesture(TapGesture().onEnded { crown?.give(to: node) }, isEnabled: isTakenWithTouch)
            .onAppear {
                add()
            }
            .onChange(of: settings) {
                add()
            }
            .onChange(of: canBeTurned) {
                add()
            }
            .onChange(of: node.attribute("IsFocused") == "true", initial: true) { _, isWanted in
                crown?.follow(isWanted, of: node)
            }
            .onDisappear {
                crown?.remove(node)
            }
    }

    private func add() {
        crown?.add(CrownControl(value: value, settings: settings, isEnabled: canBeTurned), of: node)
    }
}

// Over a page or a tab, the only view there that can have the focus.
struct CrownReceiver: ViewModifier {
    let crown: PageCrown
    // The page, also of a tab.
    let page: UiNode?
    let store: WatchiousStore
    @FocusState private var isFocused: Bool
    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.watchiousIsShownTab) private var isShownTab

    func body(content: Content) -> some View {
        let control = crown.control
        let settings = control?.settings ?? CrownSettings(range: SteppedRange(minimum: 0, maximum: 1, step: 1))
        let canTurn = control != nil && isOnTop
        content
            .environment(\.pageCrown, crown)
            .overlay(alignment: .topLeading) {
                Color.clear
                    .frame(width: 1, height: 1)
                    .focusable(canTurn)
                    .focused($isFocused)
                    .digitalCrownRotation(
                        control?.value ?? .constant(0),
                        from: settings.range.minimum,
                        through: settings.range.maximum,
                        by: settings.range.step,
                        sensitivity: settings.sensitivity,
                        isContinuous: settings.isContinuous,
                        isHapticFeedbackEnabled: settings.isHapticFeedbackEnabled
                    )
                    .allowsHitTesting(false)
                    .accessibilityHidden(true)
                    .task(id: Turn(request: crown.request, canTurn: canTurn)) {
                        if canTurn {
                            await takeFocus()
                        }
                    }
                    .onChange(of: isFocused) {
                        crown.noticeFocus(isFocused)
                    }
            }
            .onChange(of: isOnTop, initial: true) {
                crown.isOnTop = isOnTop
            }
            .onChange(of: isShownTab) {
                // The user went on to another tab, with a finger.
                if !isShownTab, crown.scrolls {
                    crown.takeAway()
                }
            }
    }

    private struct Turn: Equatable {
        let request: Int
        let canTurn: Bool
    }

    // Under a dialog, another page or the watch face the focus is gone too, but the control gets it back afterwards.
    private var isOnTop: Bool {
        let shown = store.navigationStack?.children.last { $0.type == "Page" || $0.type == "Dialog" }
        return isShownTab && !crown.isCovered && scenePhase == .active && shown === page
    }

    // SwiftUI takes the focus away again from a view that can't have it yet, as on a page that is still coming in.
    private func takeFocus() async {
        var held = 0
        for _ in 0..<40 where held < 3 {
            held = isFocused ? held + 1 : 0
            if held == 0 {
                zz("takes the focus")
                isFocused = true
            }
            try? await Task.sleep(for: .milliseconds(100))
            if Task.isCancelled {
                return
            }
        }
    }
}

private extension UiNode {
    // The crown turns the tabs.
    var isVerticalTab: Bool {
        type == "Tab" && parent?.attribute("Style") != "HorizontalPage"
    }
}
