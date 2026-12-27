import SwiftUI
import WatchKit

private struct ScrolledWidthKey: EnvironmentKey {
    static let defaultValue: CGFloat? = nil
}

extension EnvironmentValues {
    // Of a row in a horizontal ScrollView, which has no end: how wide a control in it can be. A long text wraps instead of going on in one
    // line. Nil anywhere else.
    var watchiousScrolledWidth: CGFloat? {
        get { self[ScrolledWidthKey.self] }
        set { self[ScrolledWidthKey.self] = newValue }
    }
}

// A ScrollView with a horizontal Orientation (ScrollView.cs): its controls are beside each other.
struct HorizontalScrollNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousLayoutParent) private var parent
    @State private var shownWidth: CGFloat?

    var body: some View {
        let fillsWidth = node.stackFillsWidth(in: parent)
        ScrollViewReader { proxy in
            HorizontalScrollLayout(fillsWidth: fillsWidth) {
                ScrollView(.horizontal) {
                    ScrolledRowLayout(minimumWidth: fillsWidth ? shownWidth ?? 0 : 0) {
                        HStackNode(node: node, store: store)
                    }
                    .background {
                        Color.clear.id(ScrollPlace.start(of: node.id))
                        Color.clear.id(ScrollPlace.end(of: node.id))
                    }
                }
                .scrollIndicators(.hidden)
                .scrollClipDisabled(node.reachesScreenEdges)
                .modifier(StartsAtEndModifier(node: node, proxy: proxy))
                .modifier(ScrollRequestsModifier(node: node, store: store, proxy: proxy))
                .onGeometryChange(for: CGFloat.self) { $0.size.width } action: { shownWidth = $0 }
            }
        }
        // One that is as wide as its content would never let a text in it grow.
        .environment(\.watchiousScrolledWidth, fillsWidth ? shownWidth : WKInterfaceDevice.current().screenBounds.width)
        .environment(\.watchiousPageHeight, .unlimited)
    }
}

// As wide as its place, or as its content where that is less in a row, and as high as its content.
private struct HorizontalScrollLayout: Layout {
    let fillsWidth: Bool

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let scrollView = subviews.first else {
            return .zero
        }
        let content = scrollView.sizeThatFits(.unspecified)
        let place = proposal.width ?? content.width
        return CGSize(width: fillsWidth ? place : min(place, content.width), height: content.height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: bounds.origin, proposal: ProposedViewSize(bounds.size))
    }
}

// What scrolls: in the middle where it is narrower than the view.
private struct ScrolledRowLayout: Layout {
    let minimumWidth: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let row = subviews.first else {
            return .zero
        }
        let size = row.sizeThatFits(.unspecified)
        return CGSize(width: max(size.width, minimumWidth), height: size.height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: CGPoint(x: bounds.midX, y: bounds.midY), anchor: .center, proposal: .unspecified)
    }
}

// An HStack, a GridRow outside a Grid, or what is in a horizontal ScrollView.
struct HStackNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousScrolledWidth) private var scrolledWidth

    var body: some View {
        // A child's VerticalOptions places it within the row's height: its frame takes the height, and the row
        // keeps the height of its tallest child.
        let hasSpacer = node.children.contains { $0.type == "Spacer" }
        let hasOwnHeight = !node.fillsHeight && node.children.contains { $0.hasVerticalOptions }
        // Nil leaves the spacing to SwiftUI.
        HStack(spacing: node.number("Spacing")) {
            ForEach(node.placedChildren) { child in
                if child.type == "Spacer" {
                    NodeView(node: child, store: store)
                } else {
                    // These limit what is in them themselves.
                    let isRow = ["HStack", "Grid", "GridRow"].contains(child.type)
                    // A Spacer takes what the others leave, so none of them stretches.
                    IdealWidthLayout(
                        isEnabled: hasSpacer && stretchingTypes.contains(child.type) && child.type != "TextField" && child.type != "Editor",
                        scrolledWidth: isRow ? nil : scrolledWidth,
                        takesAnyWidth: child.takesAnyWidth
                    ) {
                        NodeView(node: child, store: store)
                            .environment(\.watchiousScrolledWidth, isRow ? scrolledWidth : nil)
                    }
                    .transition(child.transition)
                }
            }
        }
        .fixedSize(horizontal: false, vertical: hasOwnHeight)
        .transformEnvironment(\.watchiousPageHeight) { pageHeight in
            // It is never asked again with the height that the page has for it, so a picture in it can't start with its least height.
            if hasOwnHeight, pageHeight == .fitting {
                pageHeight = .scrolling
            }
        }
        .containerPadding(node)
        .environment(\.watchiousLayoutParent, .row)
    }
}

private extension UiNode {
    // Only where nothing is beside it, and nothing cuts it off or draws a background that its content would go beyond.
    var reachesScreenEdges: Bool {
        guard attribute("Background") == nil, attributes["WidthRequest"] == nil, !keepsOwnWidth else {
            return false
        }
        var around = parent
        while let node = around, node.type != "Page", node.type != "Tab" {
            guard Self.columnTypes.contains(node.type), node.attributes["Background"] == nil else {
                return false
            }
            around = node.parent
        }
        return true
    }

    static let columnTypes: Set<String> = [
        "VStack", "DigitalCrownRotation", "Section", "ViewThatFits", "Virtualize", "VirtualizeItem", "SwipeView", "List", "ScrollView",
    ]
}
