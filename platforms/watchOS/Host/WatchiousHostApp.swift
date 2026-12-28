import os
import SwiftUI
#if DEBUG
import WidgetKit
#endif

@main
struct WatchiousHostApp: App {
    @WKApplicationDelegateAdaptor(WatchiousAppDelegate.self) private var appDelegate

    private let store = WatchiousStore.shared

    init() {
        #if DEBUG
        DebugAutomation.clearResultsIfRequested()
        #endif
        WatchiousNotifications.shared.attach()
        WatchiousAccessibilitySettings.shared.readAtStart()
        // Created here, as the C# that starts below may already call their Swift.
        _ = watchiousHostExtensions
        registerWatchiousNativeViews()
        watchious_start_runtime()
        let result = watchious_start(watchiousPatchesCallback, watchiousErrorCallback)
        if result != 0 {
            hostLog.error("watchious_start returned \(result)")
        }
        #if DEBUG
        DebugAutomation.openRouteIfRequested()
        DebugAutomation.reloadWidgetsIfRequested()
        #endif
    }

    var body: some Scene {
        WindowGroup {
            RootView(store: store)
                .modifier(WatchiousHostExtensionEvents())
                .modifier(AccessibilitySettingsReporter())
                .modifier(SimulatedAmbientModifier())
        }
        .watchiousBackgroundRefresh()
        .watchiousBackgroundTransfers()
        ProbeScenes()
    }
}

struct RootView: View {
    let store: WatchiousStore

    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.isLuminanceReduced) private var isLuminanceReduced

    var body: some View {
        ZStack {
            ForEach(store.tree.root.children) { node in
                NodeView(node: node, store: store)
            }
        }
        .modifier(ErrorModifier(store: store))
        #if DEBUG
        .task {
            await DebugAutomation.runIfRequested(store: store)
        }
        #endif
        .onChange(of: store.tree.root.children.isEmpty, initial: true) { _, isEmpty in
            if !isEmpty {
                AppStart.firstScreenIsReady()
            }
        }
        // For IAppLifecycle and IAmbientMode.
        .onChange(of: scenePhase, initial: true) { _, phase in
            WatchiousAppState.shared.update(phase: phase)
        }
        .onChange(of: isLuminanceReduced, initial: true) { _, isReduced in
            WatchiousAppState.shared.update(isLuminanceReduced: isReduced)
        }
    }
}

// The app's error over what is on the screen, which keeps its state behind it. Each sheet needs it too, as it lies over the view it
// comes from (https://github.com/Kebechet/Watchious/issues/282). SwiftUI's own alert and action sheet can't have it: there it shows after
// the answer.
struct ErrorModifier: ViewModifier {
    let store: WatchiousStore

    func body(content: Content) -> some View {
        ZStack {
            content
            if let error = store.lastError {
                let root = store.tree.root.children.first
                // Behind the error of an app that didn't start is nothing to go back to.
                ErrorOverlay(error: error, root: root) {
                    store.dismissError()
                }
                .modifier(FlowDirectionModifier(node: root))
                // A sheet has the app's theme.
                .tint(nil)
            }
        }
    }
}

private struct ErrorOverlay: View {
    let error: HostError
    // The NavigationStack, with the app's own words for the texts. Nil when the app didn't start.
    let root: UiNode?
    let onDismiss: () -> Void

    var body: some View {
        ScrollView {
            VStack(spacing: 8) {
                WholeWords(root?.attribute("ErrorText") ?? "Something went wrong")
                    .font(.headline)
                    .multilineTextAlignment(.center)
                if let root {
                    Button(root.attribute("DismissText") ?? "Dismiss", action: onDismiss)
                }
                if let details = error.details {
                    Text(details)
                        .font(.caption2)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
            .scenePadding(.horizontal)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(.black)
    }
}

#if DEBUG
// The simulator CLI cannot tap, so these launch arguments drive the UI of a Debug build for automated checks:
// --watchious-autotap clicks the first Button, --watchious-autotoggle turns on the first Toggle, and each
// --watchious-click=<text> clicks the Button with that text, one second apart (--watchious-click=<back> pops the
// navigation stack the way the back button does, --watchious-click=<dismiss> closes the error, --watchious-click=<open>
// followed by a route opens its page as a tapped notification does; --watchious-route=<route> does so at start-up). Then each
// --watchious-expect=<text> logs whether a Label shows that text, which is how the canary CI job sees that a click went
// through C# and back. Each step is also written to tmp/watchious-automation.log in the app's container: on a fresh CI
// simulator, `log show` prints the lines as <compose failure>.
@MainActor
enum DebugAutomation {
    private static let resultsFile = URL(fileURLWithPath: NSTemporaryDirectory())
        .appendingPathComponent("watchious-automation.log")

    // Before .NET starts, so that a run that hangs at start-up can't leave an earlier run's results behind.
    static func clearResultsIfRequested() {
        let prefixes = ["--watchious-autotap", "--watchious-autotoggle", "--watchious-click=", "--watchious-expect=",
                        "--watchious-labels"]
        let isRequested = ProcessInfo.processInfo.arguments.contains { argument in
            prefixes.contains { argument.hasPrefix($0) }
        }
        if isRequested {
            try? Data().write(to: resultsFile)
        }
    }

    static func openRouteIfRequested() {
        let prefix = "--watchious-route="
        if let argument = ProcessInfo.processInfo.arguments.first(where: { $0.hasPrefix(prefix) }) {
            watchious_open_route(String(argument.dropFirst(prefix.count)))
        }
    }

    // --watchious-reload-widgets: the app's widgets on the watch face and in the Smart Stack, those of its own extensions too, are asked for
    // new timelines.
    static func reloadWidgetsIfRequested() {
        if ProcessInfo.processInfo.arguments.contains("--watchious-reload-widgets") {
            WidgetCenter.shared.reloadAllTimelines()
            report("reloaded the widgets")
        }
    }

    private static func report(_ message: String) {
        hostLog.notice("\(message, privacy: .public)")
        guard let line = "[Watchious] \(message)\n".data(using: .utf8),
              let handle = try? FileHandle(forWritingTo: resultsFile) else {
            return
        }
        handle.seekToEndOfFile()
        handle.write(line)
        try? handle.close()
    }

    static func runIfRequested(store: WatchiousStore) async {
        let arguments = ProcessInfo.processInfo.arguments
        let tap = arguments.contains("--watchious-autotap")
        let toggle = arguments.contains("--watchious-autotoggle")
        let clickPrefix = "--watchious-click="
        // Percent-encoded, because launch arguments are split at spaces: --watchious-click=Send%20hello.
        let clicks = arguments.filter { $0.hasPrefix(clickPrefix) }.map { argument in
            let text = String(argument.dropFirst(clickPrefix.count))
            return text.removingPercentEncoding ?? text
        }
        let expectPrefix = "--watchious-expect="
        let expectations = arguments.filter { $0.hasPrefix(expectPrefix) }.map { argument in
            let text = String(argument.dropFirst(expectPrefix.count))
            return text.removingPercentEncoding ?? text
        }
        // Every label's text at the end, for results that can't be expected exactly (a heart rate, a duration).
        let reportsLabels = arguments.contains("--watchious-labels")
        guard tap || toggle || !clicks.isEmpty || !expectations.isEmpty || reportsLabels else {
            return
        }

        try? await Task.sleep(for: .seconds(1.5))
        if tap, let button = store.firstNode(ofType: "Button"), let id = button.eventHandlerId("click") {
            report("autotap click \(id)")
            store.dispatch(id, "click")
        }

        try? await Task.sleep(for: .seconds(0.5))
        if toggle, let toggleNode = store.firstNode(ofType: "Toggle"), let id = toggleNode.eventHandlerId("toggled") {
            report("autotoggle \(id)")
            store.dispatch(id, "toggled", value: "true")
        }

        for text in clicks {
            try? await Task.sleep(for: .seconds(1))
            if text == "<back>" {
                report("back")
                store.goBackLikeTheBackButton()
                continue
            }
            if text == "<dismiss>" {
                report("dismiss \(store.lastError == nil ? "nothing" : "the error")")
                store.dismissError()
                continue
            }
            if text.hasPrefix("<open>") {
                let route = String(text.dropFirst("<open>".count))
                report("open \(route)")
                watchious_open_route(route)
                continue
            }
            // Time for the app to get an answer (the network, a phone, a sensor).
            if text == "<wait>" {
                try? await Task.sleep(for: .seconds(3))
                continue
            }
            // An open dialog's before the page's behind it.
            let root = store.firstNode(ofType: "Dialog") ?? store.tree.root
            let button = root.first { $0.type == "Button" && $0.attribute("Text") == text }
                ?? store.tree.root.first { $0.type == "Button" && $0.attribute("Text") == text }
            if let button, let id = button.eventHandlerId("click") {
                report("click \(text) \(id)")
                store.dispatch(id, "click")
            } else {
                report("click \(text): no such button")
            }
        }

        if !expectations.isEmpty {
            try? await Task.sleep(for: .seconds(1))
        }
        for text in expectations {
            let label = store.tree.root.first { $0.type == "Label" && $0.joinedText == text }
            report("expect \(text): \(label == nil ? "missing" : "found")")
        }
        if reportsLabels {
            reportLabels(of: store.tree.root)
        }
    }

    private static func reportLabels(of node: UiNode) {
        for child in node.children {
            if child.type == "Label" {
                report("label \(child.joinedText)")
            }
            reportLabels(of: child)
        }
    }
}
#endif

@MainActor
enum ProbeViews {
    static var categories: [String] = []

    static func category(_ slot: Int) -> String {
        let id = slot < categories.count ? categories[slot] : "watchious.unused.\(slot)"
        hostLog.notice("PROBE scene \(slot, privacy: .public): \(id, privacy: .public)")
        return id
    }
}

struct ProbeScenes: Scene {
    var body: some Scene {
        WKNotificationScene(controller: ProbeController<ProbeSlot0>.self, category: ProbeViews.category(0))
        WKNotificationScene(controller: ProbeController<ProbeSlot1>.self, category: ProbeViews.category(1))
        WKNotificationScene(controller: ProbeController<ProbeSlot2>.self, category: ProbeViews.category(2))
    }
}

protocol ProbeSlot { static var index: Int { get } }
enum ProbeSlot0: ProbeSlot { static let index = 0 }
enum ProbeSlot1: ProbeSlot { static let index = 1 }
enum ProbeSlot2: ProbeSlot { static let index = 2 }

final class ProbeController<Slot: ProbeSlot>: WKUserNotificationHostingController<ProbeView> {
    private var text = "nothing yet"

    override class var isInteractive: Bool {
        hostLog.notice("PROBE isInteractive of \(Slot.index, privacy: .public)")
        return ProcessInfo.processInfo.environment["X"] == nil
    }

    override var body: ProbeView {
        hostLog.notice("PROBE body: \(self.text, privacy: .public)")
        return ProbeView(text: text)
    }

    override func didReceive(_ notification: UNNotification) {
        text = notification.request.content.body
        hostLog.notice("PROBE didReceive \(self.text, privacy: .public), state \(WKApplication.shared().applicationState.rawValue, privacy: .public), actions \(self.notificationActions.map(\.title), privacy: .public)")
    }

    override func willActivate() {
        super.willActivate()
        hostLog.notice("PROBE willActivate")
    }

    override func didDeactivate() {
        super.didDeactivate()
        hostLog.notice("PROBE didDeactivate")
    }

    deinit {
        hostLog.notice("PROBE deinit")
    }
}

struct ProbeView: View {
    let text: String
    @State private var count = 0

    var body: some View {
        VStack {
            Text(text).foregroundStyle(.green)
            Text("Probe count \(count)")
            Button("Probe plus") { count += 1 }
            GeometryReader { geometry in
                Text("Probe \(Int(geometry.size.width)) x \(Int(geometry.size.height))").font(.caption2)
            }
            .frame(height: 20)
        }
        .onAppear { hostLog.notice("PROBE appears") }
        .onDisappear { hostLog.notice("PROBE disappears") }
    }
}
