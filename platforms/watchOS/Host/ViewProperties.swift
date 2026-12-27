import SwiftUI

// What every control has in C# (View.cs), from the outside in: the margin, how it is drawn away from its place and what it repeats
// (TransformModifier), what VoiceOver says (AccessibilityModifier), whether it is enabled, its gestures, what hides it on the dimmed
// screen, what stands for it while the page loads, the opacity, the background and the size. A container puts its padding inside of that
// (containerPadding). None of it is left out when it isn't set, as SwiftUI would give the control a new identity, without its state, when
// that changes.
struct ViewPropertiesModifier: ViewModifier {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.canMove) private var canMove

    func body(content: Content) -> some View {
        let alignment = node.type == "Label" ? node.textAlignment(isLeading: isListRow || parent == .card) : .center
        let animation = canMove ? node.animation() : nil
        RequestedSizeLayout(size: RequestedSize(of: node), alignment: alignment) {
            content
        }
        .background {
            let isDrawnElsewhere = node.drawsOwnBackground || (isListRow && node.spansRow)
            let style = isDrawnElsewhere ? nil : BackgroundStyle(of: node, in: theme)
            ZStack {
                if let style {
                    BackgroundView(style: style)
                }
                // A List finds its rows by themselves. What is around a horizontal ScrollView scrolls to that for each control in it.
                if !isListRow, node.attribute("ScrollIntoView") != nil || node.type == "HorizontalScrollView" {
                    Color.clear.id(ScrollPlace.control(node.id))
                }
            }
            .animation(animation, value: style)
        }
        .animation(node.motion("Opacity", canMove: canMove)) {
            $0.opacity(node.number("Opacity") ?? 1)
        }
        .modifier(WholePlaceholderModifier(node: node))
        .redacted(reason: node.isPlaceholder ? .placeholder : [])
        .modifier(PrivateModifier(node: node))
        .modifier(GesturesModifier(node: node, store: store))
        .allowsHitTesting(node.attribute("InputTransparent") != "true" && !node.isPlaceholder)
        .disabled(node.attribute("IsEnabled") == "false")
        .modifier(AccessibilityModifier(node: node))
        .modifier(TransformModifier(node: node))
        .padding(node.thickness("Margin"))
    }
}

extension View {
    func containerPadding(_ node: UiNode) -> some View {
        padding(node.thickness("Padding"))
    }
}

extension UiNode {
    // These have a shape of their own, which their Background fills.
    var drawsOwnBackground: Bool {
        ["Button", "IconButton", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "NavigationLink", "Card", "Slider", "DatePicker", "TimePicker", "DurationPicker"].contains(type)
            // Outside of a List only this one is a row.
            || (type == "Picker" && attribute("Style") == "NavigationLink" && parent?.type != "PickerGroup")
    }

    // Whether a List's row has the control's Background all across it. One that keeps its own width only has it behind itself.
    var spansRow: Bool {
        !keepsOwnWidth && attributes["WidthRequest"] == nil
    }

    var isInvisible: Bool {
        attribute("IsVisible") == "false"
    }

    // Can be read on the Background; nil without one.
    func textColor(in theme: AppTheme) -> Color? {
        attribute("TextColor").flatMap { theme.color(Substring($0)) }
    }

    func number(_ name: String) -> CGFloat? {
        attribute(name).flatMap(Double.init).map { CGFloat($0) }
    }

    // "left top right bottom", mirrored like the rest of the layout where text runs from right to left.
    func thickness(_ name: String) -> EdgeInsets {
        guard let value = attribute(name) else {
            return EdgeInsets()
        }
        let sides = value.split(separator: " ").compactMap { Double($0) }
        guard sides.count == 4 else {
            reportUnknownValue(value, of: name, on: type)
            return EdgeInsets()
        }
        return EdgeInsets(top: sides[1], leading: sides[0], bottom: sides[3], trailing: sides[2])
    }
}

struct RequestedSize: Equatable {
    let width: CGFloat?
    let height: CGFloat?
    let minimumWidth: CGFloat
    let minimumHeight: CGFloat

    init(of node: UiNode) {
        width = node.number("WidthRequest")
        height = node.number("HeightRequest")
        minimumWidth = node.number("MinimumWidthRequest") ?? 0
        minimumHeight = node.number("MinimumHeightRequest") ?? 0
    }
}

// A control in the size it asks for, but within the space there is, which SwiftUI's own frame doesn't care about. It is in the middle
// if it doesn't fill that size, apart from a Label's text. A minimum wins over a smaller size, as in MAUI.
struct RequestedSizeLayout: Layout {
    let size: RequestedSize
    let alignment: HorizontalAlignment

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let subview = subviews.first else {
            return .zero
        }
        let own = subview.sizeThatFits(offer(proposal, to: subview))
        return CGSize(
            width: requested(size.width, minimum: size.minimumWidth, space: proposal.width) ?? max(own.width, least(size.minimumWidth, proposal.width)),
            height: requested(size.height, minimum: size.minimumHeight, space: proposal.height)
                ?? max(own.height, least(size.minimumHeight, proposal.height)))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let x = alignment == .leading ? bounds.minX : alignment == .trailing ? bounds.maxX : bounds.midX
        let anchor: UnitPoint = alignment == .leading ? .leading : alignment == .trailing ? .trailing : .center
        subviews.first?.place(at: CGPoint(x: x, y: bounds.midY), anchor: anchor, proposal: ProposedViewSize(bounds.size))
    }

    // What the control may take. One that would be smaller than its minimum is offered just that, as some fill what they are offered.
    private func offer(_ proposal: ProposedViewSize, to subview: LayoutSubview) -> ProposedViewSize {
        var offer = ProposedViewSize(
            width: requested(size.width, minimum: size.minimumWidth, space: proposal.width) ?? proposal.width,
            height: requested(size.height, minimum: size.minimumHeight, space: proposal.height) ?? proposal.height)
        guard size.minimumWidth > 0 || size.minimumHeight > 0 else {
            return offer
        }
        let own = subview.sizeThatFits(offer)
        if own.width < size.minimumWidth {
            offer.width = least(size.minimumWidth, proposal.width)
        }
        if own.height < size.minimumHeight {
            offer.height = least(size.minimumHeight, proposal.height)
        }
        return offer
    }

    private func requested(_ value: CGFloat?, minimum: CGFloat, space: CGFloat?) -> CGFloat? {
        value.map { least(max($0, minimum), space) }
    }

    private func least(_ value: CGFloat, _ space: CGFloat?) -> CGFloat {
        min(value, space ?? value)
    }
}
