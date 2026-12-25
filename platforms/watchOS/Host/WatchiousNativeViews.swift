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

// What C# sent for a NativeView. A view that reads something here in its body is drawn again when it changes. Whether it is enabled, and
// whether the screen is dimmed, is in SwiftUI's environment.
@MainActor
struct WatchiousNativeView {
    // C# adds it too (NativeViewAttributes), so that a name never means one of a control's own attributes.
    private static let prefix = "Native."

    fileprivate let node: UiNode
    fileprivate let store: WatchiousStore
    fileprivate let theme: AppTheme

    func attribute(_ name: String) -> String? {
        node.attribute(Self.prefix + name)
    }

    // A Color of C#, which can be one of the theme's.
    func color(_ name: String) -> Color? {
        attribute(name).flatMap { theme.color(Substring($0)) }
    }

    // Runs the C# handler of the event, if there is one.
    func dispatch(_ event: String, value: String? = nil) {
        guard let eventHandlerId = node.eventHandlerId(Self.prefix + event) else {
            return
        }
        store.dispatch(eventHandlerId, Self.prefix + event, value: value)
    }
}

struct NativeViewNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        let name = node.attribute("ViewName") ?? ""
        if let content = WatchiousNativeViews.views[name] {
            content(WatchiousNativeView(node: node, store: store, theme: theme))
        } else {
            UnknownNodeView(node: node, name: name, store: store)
        }
    }
}
