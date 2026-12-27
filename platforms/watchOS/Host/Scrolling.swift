import SwiftUI

// The id of what a ScrollViewProxy scrolls to. SwiftUI compares it with those of all it finds in the List or ScrollView.
enum ScrollPlace: Hashable {
    // Of a ScrollView's content. SwiftUI also finds those of a horizontal one in it.
    case start(of: UInt32)
    case end(of: UInt32)
    // A List's row, or a control anywhere else.
    case control(UInt32)
    case item(virtualize: UInt32, id: Int)
}

struct ScrollViewNode: View {
    let node: UiNode
    let store: WatchiousStore

    var body: some View {
        let children = node.placedChildren
        ScrollViewReader { proxy in
            ScrollView {
                ForEach(children) { child in
                    NodeView(node: child, store: store)
                        .containerPadding(node)
                        .scenePadding(.horizontal)
                        .background {
                            if child === children.first {
                                Color.clear.id(ScrollPlace.start(of: node.id))
                            }
                            if child === children.last {
                                Color.clear.id(ScrollPlace.end(of: node.id))
                            }
                        }
                }
            }
            .modifier(TakesCrownBack())
            .modifier(StartsAtEndModifier(node: node, proxy: proxy))
            .modifier(ScrollRequestsModifier(node: node, store: store, proxy: proxy))
        }
    }
}

// Does what C# asks a List, a ScrollView, a page or a tab for, and tells it when it is there.
struct ScrollRequestsModifier: ViewModifier {
    let node: UiNode
    let store: WatchiousStore
    let proxy: ScrollViewProxy
    @Environment(\.canMove) private var canMove
    @State private var hasUserScrolled = false

    func body(content: Content) -> some View {
        content
            .onScrollPhaseChange { _, phase in
                if phase == .interacting {
                    hasUserScrolled = true
                }
            }
            // Canceled while another page covers this one, and done once it is on the screen again.
            .task(id: node.scrollRequests.last?.key) {
                await doNewest()
            }
    }

    private func doNewest() async {
        guard let request = node.scrollRequests.last else {
            return
        }
        if let target = request.target(in: node) {
            await scroll(to: target, isAnimated: request.isAnimated && canMove)
        }
        // A newer one has started this again, and answers the older ones too: only the last one counts.
        if !Task.isCancelled {
            node.answerScrollRequests(in: store)
        }
    }

    private func scroll(to target: ScrollTarget, isAnimated: Bool) async {
        hasUserScrolled = false
        // SwiftUI doesn't know the rows and controls yet that came with the request.
        await pause(0.05)
        guard !Task.isCancelled else {
            return
        }
        if isAnimated {
            withAnimation(.easeInOut(duration: 0.5)) {
                proxy.scrollTo(target.place, anchor: target.anchor)
            }
            await pause(0.5)
        } else {
            proxy.scrollTo(target.place, anchor: target.anchor)
        }
        // Until now the height of a row that wasn't on the screen was a guess, and C# only sends a Virtualize's rows once they are there.
        for _ in 0..<30 where !hasContent(at: target.place) && !Task.isCancelled {
            await pause(0.05)
        }
        await pause(0.05)
        if !Task.isCancelled, !hasUserScrolled {
            proxy.scrollTo(target.place, anchor: target.anchor)
        }
    }

    private func hasContent(at place: ScrollPlace) -> Bool {
        guard case let .item(virtualize, id) = place, let rows = node.first(where: { $0.id == virtualize }) else {
            return true
        }
        return rows.children.contains { $0.itemId == id }
    }

    private func pause(_ seconds: Double) async {
        try? await Task.sleep(for: .seconds(seconds))
    }
}

// A List or ScrollView with StartsAtEnd stays at its end while content comes or grows, until the user or the page scrolls it away.
struct StartsAtEndModifier: ViewModifier {
    let node: UiNode
    let proxy: ScrollViewProxy
    @State private var isAtEnd = true

    func body(content: Content) -> some View {
        let startsAtEnd = node.startsAtEnd
        let isHorizontal = node.type == "HorizontalScrollView"
        // With an anchor, SwiftUI goes back to the end for each new row, also after the page has scrolled away from there.
        let anchor = startsAtEnd && isAtEnd ? node.edges.end : nil
        content
            // Not for content that is smaller than the view, which stays at the top.
            .defaultScrollAnchor(anchor, for: .initialOffset)
            .defaultScrollAnchor(anchor, for: .sizeChanges)
            .onScrollGeometryChange(for: ScrollGeometry?.self) { geometry in
                startsAtEnd ? geometry : nil
            } action: { old, new in
                guard let new else {
                    return
                }
                let isAtEnd = new.wayToEnd(isHorizontal: isHorizontal) <= 2
                // Content that comes or grows takes the end away, not the user.
                let isScrolled = old?.contentSize == new.contentSize && old?.containerSize == new.containerSize
                if isAtEnd || isScrolled {
                    self.isAtEnd = isAtEnd
                }
            }
            // Apple describes the anchors above only for a ScrollView.
            .onChange(of: startsAtEnd && node.type == "List" ? ListEnd(of: node) : nil, initial: true) { _, end in
                guard isAtEnd, let last = end?.rows.last else {
                    return
                }
                Task {
                    // SwiftUI doesn't know the new rows yet.
                    try? await Task.sleep(for: .seconds(0.05))
                    proxy.scrollTo(last, anchor: .top)
                }
            }
    }
}

private extension ScrollGeometry {
    func wayToEnd(isHorizontal: Bool) -> CGFloat {
        // The containerSize has the insets in it for a List, but not for a ScrollView. The visibleRect may be wider than a view that doesn't
        // cut off its content.
        isHorizontal
            ? contentSize.width - contentInsets.leading - containerSize.width - contentOffset.x
            : contentSize.height + contentInsets.bottom - visibleRect.maxY
    }
}

private struct ListEnd: Equatable {
    let rows: [ScrollPlace]
    // Of the last row, which may grow with it.
    let text: String

    init(of list: UiNode) {
        rows = list.rows
        var last = list.placedChildren.last
        while let part = last, part.type == "Section" || part.type == "Virtualize" {
            last = part.placedChildren.last
        }
        text = last?.allText ?? ""
    }
}

private struct ScrollTarget {
    let place: ScrollPlace
    // Nil scrolls only as far as needed to see all of it.
    let anchor: UnitPoint?
}

private extension ScrollRequest {
    func anchor(in container: UiNode) -> UnitPoint? {
        switch position {
        case "MakeVisible":
            return nil
        case "Start":
            return container.edges.start
        case "Center":
            return .center
        case "End":
            return container.edges.end
        default:
            reportUnknownValue(position, of: name, on: node.type)
            return nil
        }
    }

    // Nil when there is no such place.
    func target(in container: UiNode) -> ScrollTarget? {
        let isList = container.type == "List"
        let edges = container.edges
        let anchor = self.anchor(in: container)
        switch part {
        case "Start":
            // The other way round, a List shows its title or a header above the first row too: SwiftUI scrolls no further than the list goes.
            return isList ? container.rows.first.map { ScrollTarget(place: $0, anchor: .bottom) } : ScrollTarget(place: .start(of: container.id), anchor: edges.start)
        case "End":
            return isList ? container.rows.last.map { ScrollTarget(place: $0, anchor: .top) } : ScrollTarget(place: .end(of: container.id), anchor: edges.end)
        case "Row":
            let rows = container.rows
            return rows.isEmpty ? nil : ScrollTarget(place: rows[min(index ?? 0, rows.count - 1)], anchor: anchor)
        case "Item":
            return index.map { ScrollTarget(place: .item(virtualize: node.id, id: $0), anchor: anchor) }
        default:
            let place = isList ? container.row(with: control) : .control(control.id)
            return place.map { ScrollTarget(place: $0, anchor: anchor) }
        }
    }

    @MainActor
    func answer(in store: WatchiousStore) {
        if isDoneByAll(), let eventHandlerId = node.eventHandlerId(answerName) {
            store.dispatch(eventHandlerId, answerName, value: number)
        }
    }
}

extension UiNode {
    @MainActor
    func answerScrollRequests(in store: WatchiousStore) {
        let requests = scrollRequests
        scrollRequests.removeAll()
        for request in requests {
            request.answer(in: store)
        }
    }

    // Of a List's row.
    var scrollPlace: ScrollPlace {
        .control(id)
    }

    // Of a VirtualizeItem.
    var itemId: Int? {
        attribute("ItemId").flatMap { Int($0) }
    }
}

private extension UiNode {
    // Of a List or ScrollView.
    var edges: (start: UnitPoint, end: UnitPoint) {
        type == "HorizontalScrollView" ? (.leading, .trailing) : (.top, .bottom)
    }

    var startsAtEnd: Bool {
        attribute("StartsAtEnd") == "true"
    }

    var allText: String {
        (text ?? "") + children.map(\.allText).joined()
    }

    // Of a List or a Section in it, without the headers and footers.
    var rows: [ScrollPlace] {
        placedChildren.filter { $0.type != "Spacer" && !$0.isSectionPart }.flatMap { row -> [ScrollPlace] in
            switch row.type {
            case "Section":
                return row.rows
            case "Virtualize":
                return ItemIds.parse(row.attribute("ItemIds")).map { .item(virtualize: row.id, id: $0) }
            default:
                return [row.scrollPlace]
            }
        }
    }

    // Of a List: the row that a control is in, or the one next to its header or footer.
    func row(with control: UiNode) -> ScrollPlace? {
        var path = [control]
        while let around = path[path.count - 1].parent, around !== self {
            path.append(around)
        }
        for node in path.reversed() {
            switch node.type {
            case "Section", "Virtualize":
                continue
            case "SectionHeader":
                return node.parent?.rows.first
            case "SectionFooter":
                return node.parent?.rows.last
            case "VirtualizeItem":
                guard let virtualize = node.parent, let id = node.itemId else {
                    return nil
                }
                return .item(virtualize: virtualize.id, id: id)
            default:
                return node.scrollPlace
            }
        }
        return nil
    }
}
