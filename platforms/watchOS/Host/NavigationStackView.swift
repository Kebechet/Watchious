import SwiftUI

// The pages of a Watchious NavigationStack element. The modal ones, with those above them, are in sheets of their own (Presentations).
struct NavigationStackView: View {
    let node: UiNode
    let store: WatchiousStore

    var body: some View {
        PageLevelView(level: 0, pages: node.pageLevels.first ?? [], store: store)
            .modifier(FlowDirectionModifier(node: node))
            .environment(\.appTheme, theme)
            .tint(theme.primary)
    }

    private var theme: AppTheme {
        AppTheme(stack: node)
    }
}

// The pages of a level in SwiftUI's NavigationStack: the root or modal page first, the others pushed. The back button and edge swipe
// pop natively; the host then tells C# how many pages are left, and C# removes the rest. A page that decides itself
// (IPage.HandlesBack in C#) has a back button of the host's instead, and no edge swipe.
struct PageLevelView: View {
    let level: Int
    let pages: [UiNode]
    let store: WatchiousStore
    @State private var path: [UInt32] = []
    @Environment(\.dismiss) private var dismiss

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
        .modifier(Presentations(level: level, store: store))
        .onAppear {
            path = pushedPageIds
        }
        .onChange(of: pushedPageIds) { _, ids in
            path = ids
        }
        // C# kept the pages that the user has left already.
        .onChange(of: store.navigationStack?.attribute("CancelledBackCount")) {
            path = pushedPageIds
        }
        .onChange(of: store.automatedBackCount) {
            let isOnTop = store.navigationStack?.pageLevels.count == level + 1
            guard isOnTop, pages.count > 1 || level > 0, let page = pages.last, page.isBackEnabled else {
                return
            }
            if page.asksOnBack {
                store.askOnBack(page)
            } else if path.isEmpty {
                dismiss()
            } else {
                path.removeLast()
            }
        }
        .onChange(of: path) { _, newPath in
            let pushed = pushedPageIds
            guard newPath.count < pushed.count, newPath == Array(pushed.prefix(newPath.count)) else {
                return
            }
            store.goBack(toLevel: level, pageCount: newPath.count + 1)
        }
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
            #if DEBUG
            .modifier(TextLayoutReporter(page: page))
            #endif
    }
}

#if DEBUG
// Tells where SwiftUI has put a page's texts, and whether they are cut off.
struct TextLayoutReporter: ViewModifier {
    // Only a test sets it (Tests/Simulator/PagesCheck.swift).
    static var onTextLayouts: ((_ page: UiNode, Text.LayoutKey.Value, GeometryProxy) -> Void)?

    let page: UiNode

    @ViewBuilder
    func body(content: Content) -> some View {
        if let report = Self.onTextLayouts {
            content.overlayPreferenceValue(Text.LayoutKey.self) { layouts in
                // SwiftUI doesn't always tell when a List has scrolled.
                TimelineView(.periodic(from: .now, by: 0.05)) { _ in
                    GeometryReader { geometry in
                        let _ = report(page, layouts, geometry)
                        Color.clear
                    }
                }
                .allowsHitTesting(false)
            }
        } else {
            content
        }
    }
}
#endif

extension UiNode {
    // Of a NavigationStack: the root page with those above it, and a level more from each modal page on (INavigation.PushModalAsync in C#).
    var pageLevels: [[UiNode]] {
        var levels: [[UiNode]] = []
        for page in children where page.type == "Page" {
            if levels.isEmpty || page.isModal {
                levels.append([page])
            } else {
                levels[levels.count - 1].append(page)
            }
        }
        return levels
    }

    // Of a page.
    var isModal: Bool {
        attribute("IsModal") == "true"
    }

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
    var navigationStack: UiNode? {
        tree.root.children.first { $0.type == "NavigationStack" }
    }

    // The user did, and C# removes the pages that are not left.
    func goBack(toLevel level: Int, pageCount: Int) {
        guard let stack = navigationStack, let eventHandlerId = stack.eventHandlerId("back") else {
            return
        }
        let lowerPages = stack.pageLevels.prefix(level).joined()
        dispatch(eventHandlerId, "back", value: String(lowerPages.count + pageCount))
    }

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
    private(set) var page: UiNode?

    func with(_ node: UiNode, in theme: AppTheme) -> Screen {
        var screen = self
        screen.background = BackgroundStyle(of: node, in: theme) ?? background
        screen.backgroundAnimation = node.animation("BackgroundAnimation") ?? backgroundAnimation
        screen.title = node.attribute("Title") ?? title
        screen.toolbarItems = node.toolbarItems + toolbarItems
        screen.page = node.type == "Page" ? node : page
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
// TabView takes the whole page, and the first two keep their content off the screen's sides themselves; other content gets the same margin,
// and scrolls where it is too high (PageHeight).
struct ScreenView: View {
    let node: UiNode
    let screen: Screen
    let store: WatchiousStore
    @State private var crown: PageCrown

    init(node: UiNode, screen: Screen, store: WatchiousStore) {
        self.node = node
        self.screen = screen
        self.store = store
        _crown = State(initialValue: PageCrown(page: node, store: store))
    }

    var body: some View {
        // The tabs show what is around the content.
        let shown = node.hasTabView ? Screen() : screen
        Group {
            if let view = node.fullScreenView {
                NodeView(node: view, store: store)
                    .environment(\.watchiousLayoutParent, .screen)
                    .task(id: node.scrollRequests.last?.key) {
                        node.answerScrollRequests(in: store)
                    }
            } else if node.fillsPage {
                content
                    .environment(\.watchiousLayoutParent, .column)
                    // Here nothing scrolls, so all of it is there already.
                    .task(id: node.scrollRequests.last?.key) {
                        node.answerScrollRequests(in: store)
                    }
            } else {
                ScrollViewReader { proxy in
                    ViewThatFits(in: .vertical) {
                        content
                            .scenePadding(.horizontal)
                            .environment(\.watchiousLayoutParent, .page)
                            .environment(\.watchiousPageHeight, .fitting)
                        ScrollView {
                            content
                                .scenePadding(.horizontal)
                                .frame(maxWidth: .infinity)
                        }
                        .modifier(TakesCrownBack())
                        .environment(\.watchiousLayoutParent, .column)
                        .environment(\.watchiousPageHeight, .scrolling)
                        .onAppear { crown.isTooHigh = true }
                        .onDisappear { crown.isTooHigh = false }
                    }
                    .modifier(ScrollRequestsModifier(node: node, store: store, proxy: proxy))
                }
            }
        }
        .environment(\.watchiousScreen, screen)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .modifier(CrownReceiver(crown: crown, page: screen.page, store: store))
        // An empty title would still move the content down. Behind the content, it comes and goes without a new page's views.
        .background {
            if let title = shown.title {
                Color.clear.navigationTitle(title)
            }
        }
        .toolbar {
            PageToolbar(toolbar: Toolbar(of: shown.toolbarItems), page: shown.page, store: store)
        }
    }

    private var content: some View {
        VStack(spacing: 0) {
            ForEach(node.placedChildren) { child in
                NodeView(node: child, store: store)
            }
        }
        .animatesChildren(node.placedChildren)
    }
}
