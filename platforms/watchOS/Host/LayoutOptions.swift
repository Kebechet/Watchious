import SwiftUI

// What a control's HorizontalOptions and VerticalOptions (MAUI's LayoutOptions, see LayoutOptions.cs) place it in. A
// stack ignores its children's options along its own direction, as MAUI does.
enum LayoutParent {
    // A VStack or DigitalCrownRotation (StackLayout): places a child by its HorizontalOptions, within its own width.
    case stack
    // A Card: the same, but what has no HorizontalOptions is at the start.
    case card
    // A ScrollView or List row, which spans the screen's width: places a child by its HorizontalOptions.
    case column
    // An HStack: places a child by its VerticalOptions, within the row's height.
    case row
    // A ZStack: places a child by both, within its own size. A stack in it is only as wide as its content.
    case overlay
    // A page without a List, ScrollView or TabView: places a child by both, each with VerticalOptions in an equal share of the
    // height the others leave.
    case page
    // A page that has nothing but this control, which fills it.
    case screen
}

enum LayoutOption {
    case start, center, end, fill
}

private struct LayoutParentKey: EnvironmentKey {
    static let defaultValue = LayoutParent.column
}

extension EnvironmentValues {
    var watchiousLayoutParent: LayoutParent {
        get { self[LayoutParentKey.self] }
        set { self[LayoutParentKey.self] = newValue }
    }

    // Whether a view is a List's row itself, and not a part of one.
    var watchiousIsListRow: Bool {
        watchiousIsInList && watchiousLayoutParent == .column
    }
}

extension UiNode {
    // Not through attribute(), by which a test sees that the control's place uses the value: this only asks if there is one.
    var hasVerticalOptions: Bool {
        attributes["VerticalOptions"] != nil
    }

    var fillsPage: Bool {
        !isInvisible && (["List", "ScrollView", "TabView"].contains(type) || children.contains { $0.fillsPage })
    }

    // Not the ones in its tabs.
    var hasTabView: Bool {
        children.contains { !$0.isInvisible && ($0.type == "TabView" || $0.hasTabView) }
    }

    // Toolbar items, Wear OS's own controls, invisible ones, a section's header or footer without content, a Virtualize without items, a
    // SwipeView without a row and its actions, and a NativeView's parts draw nothing here, and must not take a place (or a stack's spacing)
    // either.
    var placedChildren: [UiNode] {
        children.filter {
            $0.type != "ToolbarItem" && !$0.type.hasPrefix("Wear.") && !$0.isInvisible && $0.type != "LeftItems" && $0.type != "RightItems"
                && $0.type != "NativePart"
                && !(($0.isSectionPart || $0.type == "SwipeView") && $0.placedChildren.isEmpty)
                && !($0.type == "Virtualize" && $0.attribute("ItemIds") == nil)
        }
    }

    // Start, Center and End keep a stack, and a control that stretches by itself, at its own width.
    var keepsOwnWidth: Bool {
        ["Start", "Center", "End"].contains(attribute("HorizontalOptions"))
    }

    // A VStack or DigitalCrownRotation.
    func stackFillsWidth(in parent: LayoutParent) -> Bool {
        parent == .overlay ? layoutOption("HorizontalOptions") == .fill : parent != .row && !keepsOwnWidth
    }

    func layoutOption(_ attribute: String) -> LayoutOption? {
        switch self.attribute(attribute) {
        case nil:
            return nil
        case "Start":
            return .start
        case "Center":
            return .center
        case "End":
            return .end
        case "Fill":
            return .fill
        case let options?:
            reportUnknownValue(options, of: attribute, on: type)
            return nil
        }
    }
}

// The controls that stretch across the width by themselves, as Wear OS's do (a linear ProgressView stretches on both
// whatever its options).
let stretchingTypes: Set<String> = ["Button", "IconButton", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "NavigationLink", "LabeledContent"]

private struct HorizontalOptionKey: LayoutValueKey {
    static let defaultValue: LayoutOption? = nil
}

private struct VerticalOptionKey: LayoutValueKey {
    static let defaultValue: LayoutOption? = nil
}

private struct KeepsIdealWidthKey: LayoutValueKey {
    static let defaultValue = false
}

private struct HeightUseKey: LayoutValueKey {
    static let defaultValue = HeightUse.own
}

// How a control's height depends on the height there is.
private enum HeightUse {
    case own
    // It takes no more than the others leave (ViewThatFits).
    case adapts
    // It takes all that the others leave (Spacer).
    case takesRest

    init(of node: UiNode) {
        self = node.type == "Spacer" || node.fillsHeight ? .takesRest : node.adaptsToHeight ? .adapts : .own
    }

    // SwiftUI's stacks give the ones with a higher priority their height first.
    var priority: Double {
        switch self {
        case .own:
            return 0
        case .adapts:
            return -1
        case .takesRest:
            return -2
        }
    }
}

struct LayoutOptionsModifier: ViewModifier {
    let node: UiNode
    @Environment(\.watchiousLayoutParent) private var parent

    @ViewBuilder
    func body(content: Content) -> some View {
        let keepsIdealWidth = node.keepsOwnWidth && stretchingTypes.contains(node.type)
        switch parent {
        case .stack, .card, .overlay:
            content
                .layoutValue(key: HorizontalOptionKey.self, value: node.layoutOption("HorizontalOptions") ?? (parent == .card ? .start : nil))
                .layoutValue(key: VerticalOptionKey.self, value: node.layoutOption("VerticalOptions"))
                .layoutValue(key: KeepsIdealWidthKey.self, value: keepsIdealWidth)
                .layoutValue(key: HeightUseKey.self, value: HeightUse(of: node))
        case .row:
            // Fill centers too: no control stretches vertically.
            let vertical = node.layoutOption("VerticalOptions")
            content
                .frame(maxHeight: vertical == nil ? nil : .infinity, alignment: Alignment(horizontal: .center, vertical: vertical.vertical))
        // It has none (NativeView.FillsScreen in C#).
        case .screen:
            content
        case .column, .page:
            let horizontal = node.layoutOption("HorizontalOptions")
            // A column has no height to be placed in.
            let ownVertical = node.layoutOption("VerticalOptions")
            let vertical = parent == .page ? ownVertical : nil
            IdealWidthLayout(isEnabled: keepsIdealWidth) {
                content
            }
            .frame(maxWidth: horizontal == nil ? nil : .infinity, alignment: Alignment(horizontal: horizontal.horizontal, vertical: .center))
            .frame(maxHeight: vertical == nil ? nil : .infinity, alignment: Alignment(horizontal: .center, vertical: vertical.vertical))
            .layoutPriority(parent == .page ? (vertical == nil ? HeightUse(of: node) : .takesRest).priority : 0)
        }
    }
}

// What LayoutOptionsModifier does for a View.
struct SpacerPlaceModifier: ViewModifier {
    let node: UiNode
    @Environment(\.watchiousLayoutParent) private var parent

    @ViewBuilder
    func body(content: Content) -> some View {
        switch parent {
        case .row, .column, .overlay, .screen:
            content
        case .stack, .card:
            content.layoutValue(key: HeightUseKey.self, value: .takesRest)
        case .page:
            content.layoutPriority(HeightUse.takesRest.priority)
        }
    }
}

extension Optional where Wrapped == LayoutOption {
    var horizontal: HorizontalAlignment {
        switch self {
        case .start:
            return .leading
        case .end:
            return .trailing
        case .center, .fill, nil:
            return .center
        }
    }

    var vertical: VerticalAlignment {
        switch self {
        case .start:
            return .top
        case .end:
            return .bottom
        case .center, .fill, nil:
            return .center
        }
    }
}

// A control that stretches by itself, at its own width but never wider than the space: a fixed size would let a long
// text run off the screen instead of wrapping.
private func idealWidthProposal(_ subview: LayoutSubview, width: CGFloat?) -> ProposedViewSize {
    let ideal = subview.sizeThatFits(.unspecified).width
    return ProposedViewSize(width: min(ideal, width ?? ideal), height: nil)
}

// For the children of the host's own stacks.
extension LayoutSubview {
    func sizeInStack(_ proposal: ProposedViewSize) -> CGSize {
        guard self[KeepsIdealWidthKey.self] else {
            return sizeThatFits(proposal)
        }
        return sizeThatFits(ProposedViewSize(width: idealWidthProposal(self, width: proposal.width).width, height: proposal.height))
    }

    // By its own options.
    func place(in bounds: CGRect, size: CGSize) {
        let x: CGFloat
        switch self[HorizontalOptionKey.self] {
        case .start:
            x = bounds.minX
        case .end:
            x = bounds.maxX - size.width
        case .center, .fill, nil:
            x = bounds.minX + (bounds.width - size.width) / 2
        }
        let y: CGFloat
        switch self[VerticalOptionKey.self] {
        case .start:
            y = bounds.minY
        case .end:
            y = bounds.maxY - size.height
        case .center, .fill, nil:
            y = bounds.minY + (bounds.height - size.height) / 2
        }
        place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(size))
    }
}

struct IdealWidthLayout: Layout {
    let isEnabled: Bool
    // How wide it can be in a row that has no end (watchiousScrolledWidth), and whether it always is.
    var scrolledWidth: CGFloat?
    var takesAnyWidth = false

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let subview = subviews.first else {
            return .zero
        }
        if proposal.width == nil, let scrolledWidth {
            let width = takesAnyWidth ? scrolledWidth : min(subview.sizeThatFits(.unspecified).width, scrolledWidth)
            return subview.sizeThatFits(ProposedViewSize(width: width, height: proposal.height))
        }
        return subview.sizeThatFits(isEnabled ? idealWidthProposal(subview, width: proposal.width) : proposal)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: bounds.origin, proposal: ProposedViewSize(bounds.size))
    }
}

// A VStack whose children each sit where their HorizontalOptions put them, within the stack's own width. SwiftUI's
// VStack aligns all its children alike, and a child's frame with an unlimited width would widen the stack (and push an
// HStack's other children aside) instead. The stack spans the width it is offered, as MAUI's default Fill does, unless
// it is in a row or its own options keep its width; then it is as wide as its widest child. With a Spacer in it, it also takes the
// height it is offered.
struct StackLayout: Layout {
    let spacing: CGFloat?
    let fillsWidth: Bool

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        if proposal.height == .infinity, subviews.contains(where: { $0[HeightUseKey.self] == .takesRest }) {
            let size = sizeThatFits(proposal: ProposedViewSize(width: proposal.width, height: nil), subviews: subviews, cache: &cache)
            return CGSize(width: size.width, height: .infinity)
        }
        let sizes = sizes(of: subviews, in: proposal)
        let widest = sizes.map(\.width).max() ?? 0
        let width = fillsWidth ? (proposal.width ?? widest) : widest
        return CGSize(width: width, height: sizes.map(\.height).reduce(0, +) + gaps(subviews).reduce(0, +))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let gaps = gaps(subviews)
        // Its own height can be a hair less than what its children add up to again, and a ViewThatFits would show another one.
        let sizes = sizes(of: subviews, in: ProposedViewSize(width: bounds.width, height: bounds.height + 0.01))
        var y = bounds.minY
        for (index, subview) in subviews.enumerated() {
            let size = sizes[index]
            subview.place(in: CGRect(x: bounds.minX, y: y, width: bounds.width, height: size.height), size: size)
            y += size.height + (index < gaps.count ? gaps[index] : 0)
        }
    }

    private func sizes(of subviews: Subviews, in proposal: ProposedViewSize) -> [CGSize] {
        let width = proposal.width
        var sizes = subviews.map { $0[HeightUseKey.self] == .own ? $0.sizeInStack(ProposedViewSize(width: width, height: nil)) : .zero }
        let adapting = subviews.indices.filter { subviews[$0][HeightUseKey.self] == .adapts }
        let takingRest = subviews.indices.filter { subviews[$0][HeightUseKey.self] == .takesRest }
        guard let height = proposal.height, height != .infinity else {
            for index in adapting + takingRest {
                sizes[index] = subviews[index].sizeInStack(ProposedViewSize(width: width, height: nil))
            }
            return sizes
        }

        let least = takingRest.map { subviews[$0].sizeInStack(ProposedViewSize(width: width, height: 0)).height }
        var left = height - gaps(subviews).reduce(0, +) - sizes.map(\.height).reduce(0, +)
        for index in adapting {
            sizes[index] = subviews[index].sizeInStack(ProposedViewSize(width: width, height: max(left - least.reduce(0, +), 0)))
            left -= sizes[index].height
        }
        // Each gets an equal share, unless it needs more.
        for (position, item) in zip(takingRest, least).sorted(by: { $0.1 > $1.1 }).enumerated() {
            let share = max(item.1, left / CGFloat(takingRest.count - position))
            sizes[item.0] = CGSize(width: subviews[item.0].sizeInStack(ProposedViewSize(width: width, height: share)).width, height: share)
            left -= share
        }
        return sizes
    }

    // Without Spacing, SwiftUI's own spacing between each pair of controls, as a VStack has.
    private func gaps(_ subviews: Subviews) -> [CGFloat] {
        guard subviews.count > 1 else {
            return []
        }
        return (0..<subviews.count - 1).map { index in
            spacing ?? subviews[index].spacing.distance(to: subviews[index + 1].spacing, along: .vertical)
        }
    }
}
