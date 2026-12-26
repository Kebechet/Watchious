import SwiftUI

// What a page's ToolbarItems become (ToolbarItemPlacement in C#), wherever the page puts them.
struct Toolbar {
    struct Item: Identifiable {
        let node: UiNode
        // Whether neither the item nor a control around it is disabled.
        let isEnabled: Bool

        var id: UInt32 { node.id }

        // The text stands in for a symbol that this watchOS doesn't have.
        var symbolName: String? {
            node.symbolName.flatMap { UIImage(systemName: $0) != nil || node.attribute("Text") == nil ? $0 : nil }
        }
    }

    private(set) var primary: Item?
    private(set) var topLeading: Item?
    private(set) var topTrailing: Item?
    private(set) var bottom: [Item] = []

    init(of items: [Item]) {
        items.forEach { add($0) }
    }

    // SwiftUI shows only one item in each of the top corners, and the middle of the bottom bar has place for one too, so each further one
    // goes to the bottom.
    private mutating func add(_ item: Item) {
        switch placement(of: item.node) {
        case nil where primary == nil:
            primary = item
        case "TopLeading" where topLeading == nil:
            topLeading = item
        case "TopTrailing" where topTrailing == nil:
            topTrailing = item
        default:
            bottom.append(item)
        }
    }

    // Nil is Primary, the default.
    private func placement(of node: UiNode) -> String? {
        let placement = node.attribute("Placement")
        guard let placement, !["TopLeading", "TopTrailing", "Bottom"].contains(placement) else {
            return placement
        }
        reportUnknownValue(placement, of: "Placement", on: node.type)
        return nil
    }
}

extension UiNode {
    // The ones of a page or a tab. Those in a TabView are its tabs' own. And the rows of a Virtualize come and go while the user scrolls.
    var toolbarItems: [Toolbar.Item] {
        children.flatMap { $0.toolbarItems(isParentEnabled: true) }
    }

    private func toolbarItems(isParentEnabled: Bool) -> [Toolbar.Item] {
        guard !isInvisible, type != "TabView", type != "Virtualize" else {
            return []
        }
        let isEnabled = isParentEnabled && attribute("IsEnabled") != "false"
        return type == "ToolbarItem"
            ? [Toolbar.Item(node: self, isEnabled: isEnabled)]
            : children.flatMap { $0.toolbarItems(isParentEnabled: isEnabled) }
    }
}

struct PageToolbar: ToolbarContent {
    let toolbar: Toolbar
    let page: UiNode?
    let store: WatchiousStore

    var body: some ToolbarContent {
        // As with SwiftUI's own back button, an item in its place wins.
        if let page, page.isModal {
            ToolbarItem(placement: .cancellationAction) {
                closeItem(of: page)
            }
        } else if let item = toolbar.topLeading {
            ToolbarItem(placement: .topBarLeading) {
                ToolbarButton(item: item, store: store)
            }
        } else if let page, page.asksOnBack {
            ToolbarItem(placement: .topBarLeading) {
                BackButton(page: page, store: store)
            }
        }
        if let item = toolbar.topTrailing {
            ToolbarItem(placement: .topBarTrailing) {
                ToolbarButton(item: item, store: store)
            }
        }
        if toolbar.primary != nil || !toolbar.bottom.isEmpty {
            ToolbarItemGroup(placement: .bottomBar) {
                bottomItems
            }
        }
    }

    // SwiftUI shows its close button, or whatever isn't empty here instead.
    @ViewBuilder
    private func closeItem(of page: UiNode) -> some View {
        if let item = toolbar.topLeading {
            ToolbarButton(item: item, store: store)
        } else if page.asksOnBack {
            Button(role: .close) {
                store.askOnBack(page)
            }
        } else if !page.isBackEnabled {
            Color.clear
                .frame(width: 1, height: 1)
                .accessibilityHidden(true)
        }
    }

    // The main action in the middle, with half of the others on each side. A single other one has its counterpart hidden, which keeps
    // the main action there.
    @ViewBuilder
    private var bottomItems: some View {
        if let primary = toolbar.primary {
            let half = (toolbar.bottom.count + 1) / 2
            ForEach(toolbar.bottom.prefix(half)) { ToolbarButton(item: $0, store: store) }
            PrimaryToolbarButton(item: primary, store: store)
            ForEach(toolbar.bottom.dropFirst(half)) { ToolbarButton(item: $0, store: store) }
            if toolbar.bottom.count == 1 {
                ToolbarButton(item: toolbar.bottom[0], store: store).hidden()
            }
        } else {
            ForEach(toolbar.bottom) { ToolbarButton(item: $0, store: store) }
        }
    }
}

// Looks as SwiftUI's own.
private struct BackButton: View {
    let page: UiNode
    let store: WatchiousStore

    var body: some View {
        Button {
            store.askOnBack(page)
        } label: {
            Image(systemName: "chevron.backward")
        }
        .accessibilityLabel(store.tree.root.children.first?.attribute("BackText") ?? "Back")
    }
}

private struct PrimaryToolbarButton: View {
    let item: Toolbar.Item
    let store: WatchiousStore

    var body: some View {
        ToolbarButton(item: item, store: store)
            // Only an icon: a large text would leave no room for the other items.
            .controlSize(item.symbolName == nil ? .regular : .large)
            .handGestureShortcut(.primaryAction)
    }
}

private struct ToolbarButton: View {
    let item: Toolbar.Item
    let store: WatchiousStore

    var body: some View {
        let text = item.node.attribute("Text")
        Button {
            if let eventHandlerId = item.node.eventHandlerId("click") {
                store.dispatch(eventHandlerId, "click", value: nil)
            }
        } label: {
            if let symbolName = item.symbolName {
                SymbolImage(name: symbolName)
                    .accessibilityLabel(ifSet: text)
            } else {
                Text(text ?? "")
            }
        }
        .disabled(!item.isEnabled)
        .modifier(AccessibilityModifier(node: item.node))
    }
}
