import SwiftUI

// A TabView in SwiftUI's TabView, which fills the page. Each Tab has all that a page has: its background, title and toolbar.
struct TabViewNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousScreen) private var page
    @Environment(\.appTheme) private var theme
    // The user turns the tabs without waiting for C#, and only a change of the SelectedIndex turns them from there.
    @State private var shownIndex: Int
    @State private var knownIndex: Int

    init(node: UiNode, store: WatchiousStore) {
        self.node = node
        self.store = store
        _shownIndex = State(initialValue: node.selectedIndex)
        _knownIndex = State(initialValue: node.selectedIndex)
    }

    var body: some View {
        let tabs = node.children.filter { $0.type == "Tab" }
        tabView(tabs)
            .onChange(of: node.selectedIndex) { _, index in
                if index != knownIndex {
                    knownIndex = index
                    shownIndex = index
                }
            }
    }

    @ViewBuilder
    private func tabView(_ tabs: [UiNode]) -> some View {
        let style = node.attribute("Style")
        if style == "HorizontalPage" {
            TabView(selection: selection(count: tabs.count)) {
                ForEach(Array(tabs.enumerated()), id: \.element.id) { index, tab in
                    let screen = page.with(tab, in: theme)
                    ScreenView(node: tab, screen: screen, store: store)
                        .environment(\.watchiousIsShownTab, index == selection(count: tabs.count).wrappedValue)
                        // Side by side, SwiftUI goes on showing the first tab's containerBackground.
                        .background {
                            PageBackgroundView(screen: screen)
                                .ignoresSafeArea()
                        }
                        .tag(index)
                }
            }
            .tabViewStyle(.page)
        } else {
            TabView(selection: selection(count: tabs.count)) {
                ForEach(Array(tabs.enumerated()), id: \.element.id) { index, tab in
                    let screen = page.with(tab, in: theme)
                    ScreenView(node: tab, screen: screen, store: store)
                        .environment(\.watchiousIsShownTab, index == selection(count: tabs.count).wrappedValue)
                        .containerBackground(for: .tabView) {
                            PageBackgroundView(screen: screen)
                        }
                        .tag(index)
                }
            }
            .tabViewStyle(.verticalPage)
            .onAppear {
                if let style, style != "VerticalPage" {
                    reportUnknownValue(style, of: "Style", on: node.type)
                }
            }
        }
    }

    private func selection(count: Int) -> Binding<Int> {
        Binding(
            get: { min(max(shownIndex, 0), max(count - 1, 0)) },
            set: { index in
                shownIndex = index
                guard index != knownIndex, let eventHandlerId = node.eventHandlerId("selected") else {
                    return
                }
                knownIndex = index
                store.dispatch(eventHandlerId, "selected", value: String(index))
            }
        )
    }
}

private extension UiNode {
    var selectedIndex: Int {
        attribute("SelectedIndex").flatMap { Int($0) } ?? 0
    }
}
