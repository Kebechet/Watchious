import SwiftUI

// The rows of a Virtualize (Virtualize.cs) in a List. C# sends an id for each of its items, and the content of only those near the screen,
// which the host tells it.
struct VirtualRows: View {
    let node: UiNode
    let store: WatchiousStore
    @State private var shown = ShownRows()

    var body: some View {
        ForEach(ItemIds.parse(node.attribute("ItemIds")), id: \.self) { id in
            VirtualRow(node: node, id: id, store: store, shown: shown)
        }
    }
}

private struct VirtualRow: View {
    let node: UiNode
    let id: Int
    let store: WatchiousStore
    let shown: ShownRows
    @Environment(\.appTheme) private var theme

    var body: some View {
        let row = node.children.first { $0.attribute("ItemId") == String(id) }?.rowOfItem
        // One view whatever is in it, or SwiftUI would make the rows of all the items to count them.
        ZStack {
            if let row {
                NodeView(node: row, store: store)
                    .foregroundStyle(theme.onSurface.map { AnyShapeStyle($0) } ?? AnyShapeStyle(.foreground))
                    .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { shown.setHeight($0, of: id) }
            } else {
                // Until C# has sent it.
                Color.clear
                    .frame(height: shown.height(of: id))
            }
        }
        .listRowBackground(ListRowBackground(row: row ?? node))
        .listRowInsets(row?.type == "Slider" ? EdgeInsets() : nil)
        .onAppear { shown.appear(id, of: node, in: store) }
        .onDisappear { shown.disappear(id, of: node, in: store) }
        // C# has only guessed where the rows are now.
        .onChange(of: node.attribute("ItemIds")) { shown.tellSoon(of: node, in: store) }
    }
}

// Which of the rows are on the screen. They come and go one by one, and C# hears of them once the list has finished.
@MainActor
private final class ShownRows {
    private var heights: [Int: CGFloat] = [:]
    private var lastHeight: CGFloat = 24
    private var ids: Set<Int> = []
    private var told = ""
    private var isTelling = false

    // The one it had, or that of the row that was drawn last.
    func height(of id: Int) -> CGFloat {
        heights[id] ?? lastHeight
    }

    func setHeight(_ height: CGFloat, of id: Int) {
        heights[id] = height
        lastHeight = height
    }

    func appear(_ id: Int, of node: UiNode, in store: WatchiousStore) {
        ids.insert(id)
        tellSoon(of: node, in: store)
    }

    func disappear(_ id: Int, of node: UiNode, in store: WatchiousStore) {
        ids.remove(id)
        tellSoon(of: node, in: store)
    }

    func tellSoon(of node: UiNode, in store: WatchiousStore) {
        guard !isTelling else {
            return
        }
        isTelling = true
        Task { @MainActor in
            isTelling = false
            tell(of: node, in: store)
        }
    }

    private func tell(of node: UiNode, in store: WatchiousStore) {
        let ranges = node.attribute("ItemIds")
        let itemIds = ItemIds.parse(ranges)
        // None while another page is on top of the list.
        guard let first = itemIds.firstIndex(where: ids.contains), let last = itemIds.lastIndex(where: ids.contains) else {
            return
        }
        let range = "\(first) \(last)"
        let shown = "\(ranges ?? "") \(range)"
        if shown != told {
            told = shown
            node.tellShownRows(range, in: store)
        }
    }
}

// Outside a List all the rows are there.
struct VirtualizeNode: View {
    let node: UiNode
    let store: WatchiousStore

    var body: some View {
        StackLayout(spacing: nil, fillsWidth: true) {
            ForEach(node.placedChildren) { child in
                NodeView(node: child, store: store)
            }
        }
        .environment(\.watchiousLayoutParent, .stack)
        .onChange(of: ItemIds.parse(node.attribute("ItemIds")).count, initial: true) { _, count in
            node.tellShownRows("0 \(count - 1)", in: store)
        }
    }
}

private extension UiNode {
    // One control is the row itself, with its place and its background. Several are a stack.
    var rowOfItem: UiNode {
        let controls = placedChildren
        return controls.count == 1 ? controls[0] : self
    }

    @MainActor
    func tellShownRows(_ range: String, in store: WatchiousStore) {
        if let eventHandlerId = eventHandlerId("range") {
            store.dispatch(eventHandlerId, "range", value: range)
        }
    }
}
