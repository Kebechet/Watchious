import SwiftUI

// The SwiftUI views of an app, or of a package, that its pages show with a NativeView of C#. They are registered when the app starts, under
// the names that its composables have in the Wear OS host:
//
//   enum ChartViews: WatchiousNativeViewSource {
//       static func register() {
//           WatchiousNativeViews.register("LineChart") { LineChart(view: $0) }
//       }
//   }
//
// The WatchiousWatchOSHostSource item of the file names the type in NativeViewSource, and Watchious.Sdk generates
// registerWatchiousNativeViews(), which calls it.
@MainActor
protocol WatchiousNativeViewSource {
    static func register()
}

@MainActor
enum WatchiousNativeViews {
    fileprivate static var views: [String: (WatchiousNativeView) -> AnyView] = [:]

    static func register<Content: View>(_ name: String, @ViewBuilder _ content: @escaping (WatchiousNativeView) -> Content) {
        precondition(views[name] == nil, "There is already a native view with the name \(name).")
        views[name] = { AnyView(content($0)) }
    }
}

// What C# sent for a NativeView or a NativePart. A view that reads something here in its body is drawn again when it changes.
@MainActor
protocol WatchiousNativeNode {
    var content: WatchiousNativeContent { get }
}

@MainActor
struct WatchiousNativeContent {
    fileprivate let node: UiNode
    fileprivate let store: WatchiousStore
    fileprivate let theme: AppTheme
}

// C# adds it too (NativeViewAttributes), so that a name never means one of a control's own attributes.
private let nativePrefix = "Native."

extension WatchiousNativeNode {
    func attribute(_ name: String) -> String? {
        content.node.attribute(nativePrefix + name)
    }

    // A Color of C#, which can be one of the theme's.
    func color(_ name: String) -> Color? {
        attribute(name).flatMap { content.theme.color(Substring($0)) }
    }

    // Runs the C# handler of the event, if there is one.
    func dispatch(_ event: String, value: String? = nil) {
        guard let eventHandlerId = content.node.eventHandlerId(nativePrefix + event) else {
            return
        }
        content.store.dispatch(eventHandlerId, nativePrefix + event, value: value)
    }
}

// Whether it is enabled, and whether the screen is dimmed, is in SwiftUI's environment.
struct WatchiousNativeView: WatchiousNativeNode {
    let content: WatchiousNativeContent
    // Whether it has the whole screen (NativeView.FillsScreen in C#). What should go on under the time and the page's toolbar items uses
    // ignoresSafeArea().
    let isFullScreen: Bool

    // In the order that they have in C#.
    var parts: [WatchiousNativePart] {
        content.node.children.filter { $0.type == "NativePart" }.map { part in
            WatchiousNativePart(id: part.id, content: WatchiousNativeContent(node: part, store: content.store, theme: content.theme))
        }
    }
}

// Such as a pin of a map.
struct WatchiousNativePart: WatchiousNativeNode, Identifiable {
    // Stays the same as long as C# has the part, also when others come and go.
    let id: UInt32
    let content: WatchiousNativeContent

    var name: String {
        content.node.attribute("PartName") ?? ""
    }
}

extension UiNode {
    // Of a page or a tab: the view that is all there is on it, and wants the whole screen.
    var fullScreenView: UiNode? {
        let placed = placedChildren
        return placed.count == 1 && placed[0].fillsScreen ? placed[0] : nil
    }

    private var fillsScreen: Bool {
        type == "Apple.NowPlayingView" || (type == "NativeView" && attribute("FillsScreen") == "true")
    }
}

struct NativeViewNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let name = node.attribute("ViewName") ?? ""
        if let content = WatchiousNativeViews.views[name] {
            content(WatchiousNativeView(content: WatchiousNativeContent(node: node, store: store, theme: theme), isFullScreen: parent == .screen))
        } else {
            UnknownNodeView(node: node, name: name, store: store)
        }
    }
}
