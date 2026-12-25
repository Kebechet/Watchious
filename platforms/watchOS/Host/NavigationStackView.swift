import SwiftUI

// The pages of a Watchious NavigationStack element in SwiftUI's NavigationStack: the root page first, the others
// pushed. The back button and edge swipe pop natively; the host then tells C# how many pages are left, and C#
// removes the rest. A page that decides itself (IPage.HandlesBack in C#) has a back button of the host's instead, and no edge swipe.
struct NavigationStackView: View {
    let node: UiNode
    let store: WatchiousStore
    @State private var path: [UInt32] = []

    var body: some View {
        NavigationStack(path: $path) {
            if let root = pages.first {
                // By its id: another root page starts at its top, and not where the one before it was scrolled to.
                PageView(page: root, store: store)
                    .id(root.id)
                    .navigationDestination(for: UInt32.self) { id in
                        if let page = pages.first(where: { $0.id == id }) {
                            PageView(page: page, store: store)
                        }
                    }
            }
        }
        .modifier(OpenDialog(store: store))
        .modifier(FlowDirectionModifier(node: node))
        .environment(\.appTheme, theme)
        .tint(theme.primary)
        .onAppear {
            path = pushedPageIds
        }
        .onChange(of: pushedPageIds) { _, ids in
            path = ids
        }
        // C# kept the pages that the user has left already.
        .onChange(of: node.attribute("CancelledBackCount")) {
            path = pushedPageIds
        }
        .onChange(of: store.automatedBackCount) {
            guard !path.isEmpty, let page = pages.last, page.isBackEnabled else {
                return
            }
            if page.asksOnBack {
                store.askOnBack(page)
            } else {
                path.removeLast()
            }
        }
        .onChange(of: path) { _, newPath in
            let pushed = pushedPageIds
            guard newPath.count < pushed.count, newPath == Array(pushed.prefix(newPath.count)),
                  let eventHandlerId = node.eventHandlerId("back") else {
                return
            }
            store.dispatch(eventHandlerId, "back", value: String(newPath.count + 1))
        }
    }

    private var theme: AppTheme {
        AppTheme(stack: node)
    }

    private var pages: [UiNode] {
        node.children.filter { $0.type == "Page" }
    }

    private var pushedPageIds: [UInt32] {
        pages.dropFirst().map(\.id)
    }
}

struct PageView: View {
    let page: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        let screen = Screen().with(page, in: theme)
        ScreenView(node: page, screen: screen, store: store)
            .containerBackground(for: .navigation) {
                PageBackgroundView(screen: screen)
            }
            // This stops the edge swipe too.
            .navigationBarBackButtonHidden(!page.isBackEnabled || page.asksOnBack)
            .modifier(FlowDirectionModifier(node: page))
            // The NavigationStack gives each page the screen's own state again.
            .modifier(SimulatedAmbientModifier())
    }
}

extension UiNode {
    // Of a page.
    var isBackEnabled: Bool {
        attribute("IsBackEnabled") != "false"
    }

    // C# decides whether the user may leave the page.
    var asksOnBack: Bool {
        isBackEnabled && eventHandlerId("backpressed") != nil
    }
}

extension WatchiousStore {
    func askOnBack(_ page: UiNode) {
        if let eventHandlerId = page.eventHandlerId("backpressed") {
            dispatch(eventHandlerId, "backpressed", value: nil)
        }
    }
}

// What a page or a TabView's tab shows around its content. A tab has that of its page too, after its own.
struct Screen {
    private(set) var background: BackgroundStyle?
    private(set) var backgroundAnimation: Animation?
    private(set) var title: String?
    private(set) var toolbarItems: [Toolbar.Item] = []
    private(set) var askedPage: UiNode?

    func with(_ node: UiNode, in theme: AppTheme) -> Screen {
        var screen = self
        screen.background = BackgroundStyle(of: node, in: theme) ?? background
        screen.backgroundAnimation = node.animation("BackgroundAnimation") ?? backgroundAnimation
        screen.title = node.attribute("Title") ?? title
        screen.toolbarItems = node.toolbarItems + toolbarItems
        screen.askedPage = node.asksOnBack ? node : askedPage
        return screen
    }
}

private struct ScreenKey: EnvironmentKey {
    static let defaultValue = Screen()
}

extension EnvironmentValues {
    var watchiousScreen: Screen {
        get { self[ScreenKey.self] }
        set { self[ScreenKey.self] = newValue }
    }
}

// The content of a page or a tab in the middle of the screen, unless its controls' options put it elsewhere. A List, ScrollView or
// TabView takes the whole page, and the first two keep their content off the screen's sides themselves; other content gets the same margin.
struct ScreenView: View {
    let node: UiNode
    let screen: Screen
    let store: WatchiousStore

    var body: some View {
        // The tabs show what is around the content.
        let shown = node.hasTabView ? Screen() : screen
        VStack(spacing: 0) {
            ForEach(node.placedChildren) { child in
                NodeView(node: child, store: store)
            }
        }
        .animatesChildren(node.placedChildren)
        .environment(\.watchiousScreen, screen)
        .environment(\.watchiousLayoutParent, node.fillsPage ? .column : .page)
        .scenePadding(node.fillsPage ? [] : .horizontal)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        // An empty title would still move the content down. Behind the content, it comes and goes without a new page's views.
        .background {
            if let title = shown.title {
                Color.clear.navigationTitle(title)
            }
        }
        .toolbar {
            PageToolbar(toolbar: Toolbar(of: shown.toolbarItems), askedPage: shown.askedPage, store: store)
        }
    }
}
