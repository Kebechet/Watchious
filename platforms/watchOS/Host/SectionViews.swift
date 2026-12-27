import SwiftUI

// A List's rows and its sections (Section.cs). SwiftUI makes only the rows on the screen, also with sections among them.
struct ListRows: View {
    let nodes: [UiNode]
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        ForEach(nodes.filter { $0.type != "Spacer" }, id: \.scrollPlace) { row in
            if row.type == "Section" {
                Section {
                    ListRows(nodes: row.placedChildren.filter { !$0.isSectionPart }, store: store)
                } header: {
                    part("SectionHeader", of: row)
                } footer: {
                    part("SectionFooter", of: row)
                }
                .disabled(row.attribute("IsEnabled") == "false")
            } else if row.type == "Virtualize" {
                VirtualRows(node: row, store: store)
            } else if row.type == "SwipeView" {
                self.row(row.onlyControl)
                    .modifier(SwipeActionsModifier(swipeView: row, store: store))
            } else {
                self.row(row)
            }
        }
    }

    private func row(_ node: UiNode) -> some View {
        NodeView(node: node, store: store)
            .foregroundStyle(theme.onSurface.map { AnyShapeStyle($0) } ?? AnyShapeStyle(.foreground))
            .listRowBackground(ListRowBackground(row: node))
            .listRowInsets(node.listRowInsets)
    }

    @ViewBuilder
    private func part(_ type: String, of section: UiNode) -> some View {
        if let part = section.placedChildren.first(where: { $0.type == type }) {
            SectionPartView(node: part, store: store)
        }
    }
}

extension UiNode {
    // Nil for SwiftUI's own.
    var listRowInsets: EdgeInsets? {
        // They have the shape of a row themselves, or go on beyond it.
        type == "Slider" || type == "HorizontalScrollView" ? EdgeInsets() : nil
    }
}

// The header or footer of a section. SwiftUI only gives it its look in a List.
struct SectionPartView: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousIsInList) private var isInList

    var body: some View {
        if isInList {
            content
        } else if node.type == "SectionHeader" {
            content
                .font(.footnote.weight(.semibold))
                .frame(maxWidth: .infinity, alignment: .leading)
                .accessibilityAddTraits(.isHeader)
        } else {
            content
                .font(.footnote)
                .foregroundStyle(.secondary)
                .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    private var content: some View {
        HStack(spacing: 6) {
            ForEach(node.placedChildren) { child in
                NodeView(node: child, store: store)
            }
        }
        .multilineTextAlignment(.leading)
        .environment(\.watchiousLayoutParent, .row)
        .environment(\.watchiousIsInSectionPart, true)
    }
}

struct LabeledContentNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        let text = node.attribute("Text") ?? ""
        LabeledRow(labelWords: text, valueWords: node.attribute("Value")) {
            WholeWords(text)
        } value: {
            Group {
                if let value = node.attribute("Value") {
                    WholeWords(value)
                } else {
                    HStack {
                        ForEach(node.placedChildren) { child in
                            NodeView(node: child, store: store)
                        }
                    }
                    .environment(\.watchiousLayoutParent, .row)
                }
            }
            // SwiftUI's own, which it doesn't derive from the color of the row.
            .foregroundStyle(.secondary)
        }
        .foregroundStyle(ifSet: node.textColor(in: theme))
        .accessibilityElement(children: .combine)
    }
}

// Looks like SwiftUI's LabeledContent, but has the value below the label where a word of one of them is wider than its share.
private struct LabeledRow<Label: View, Value: View>: View {
    let labelWords: String
    // Nil for controls instead of a text.
    let valueWords: String?
    @ViewBuilder let label: Label
    @ViewBuilder let value: Value

    var body: some View {
        LabeledRowLayout(hasValueWords: valueWords != nil) {
            label
            value
            words(labelWords)
            words(valueWords ?? "")
        }
    }

    private func words(_ text: String) -> some View {
        Text(widestWords(in: text).joined(separator: "\n"))
            .fixedSize()
            .onlyMeasured()
    }
}

private struct LabeledRowLayout: Layout {
    let hasValueWords: Bool

    private struct Row {
        let label: CGSize
        let value: CGSize
        let isBelow: Bool
        let gap: CGFloat
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let row = arrange(subviews, width: proposal.width)
        let width = row.isBelow ? max(row.label.width, row.value.width) : row.label.width + row.gap + row.value.width
        return CGSize(
            width: proposal.width.map { max($0, 0) } ?? width,
            height: row.isBelow ? row.label.height + row.value.height : max(row.label.height, row.value.height))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let row = arrange(subviews, width: bounds.width + 0.01)
        if row.isBelow {
            subviews[0].place(at: bounds.origin, proposal: ProposedViewSize(row.label))
            subviews[1].place(at: CGPoint(x: bounds.minX, y: bounds.minY + row.label.height), proposal: ProposedViewSize(row.value))
        } else {
            subviews[0].place(at: CGPoint(x: bounds.minX, y: bounds.midY), anchor: .leading, proposal: ProposedViewSize(row.label))
            subviews[1].place(at: CGPoint(x: bounds.maxX, y: bounds.midY), anchor: .trailing, proposal: ProposedViewSize(row.value))
        }
        for words in subviews.dropFirst(2) {
            words.place(at: bounds.origin, proposal: .unspecified)
        }
    }

    func spacing(subviews: Subviews, cache: inout ()) -> ViewSpacing {
        subviews[0].spacing.union(subviews[1].spacing)
    }

    private func arrange(_ subviews: Subviews, width: CGFloat?) -> Row {
        let label = subviews[0].sizeThatFits(.unspecified)
        let value = subviews[1].sizeThatFits(.unspecified)
        let gap = subviews[0].spacing.distance(to: subviews[1].spacing, along: .horizontal)
        guard let width, label.width + gap + value.width > width else {
            return Row(label: label, value: value, isBelow: false, gap: gap)
        }
        // Each gets half, unless the other one needs less.
        let space = max(width - gap, 0)
        let labelWidth = min(label.width, max(space / 2, space - value.width))
        let valueWidth = min(value.width, space - labelWidth)
        let labelWord = subviews[2].sizeThatFits(.unspecified).width
        let valueWord = hasValueWords ? subviews[3].sizeThatFits(.unspecified).width : value.width
        let isBelow = labelWord > labelWidth || valueWord > valueWidth
        return Row(
            label: subviews[0].sizeThatFits(ProposedViewSize(width: isBelow ? width : labelWidth, height: nil)),
            value: subviews[1].sizeThatFits(ProposedViewSize(width: isBelow ? width : valueWidth, height: nil)),
            isBelow: isBelow, gap: gap)
    }
}

// What is in the button of a NavigationLink. SwiftUI's own shows no chevron on a watch.
struct NavigationLinkLabel: View {
    let node: UiNode
    @Environment(\.watchiousIsListRow) private var isListRow

    var body: some View {
        let text = node.attribute("Text") ?? ""
        let title = StyledText(text: MeasuredText(text), node: node, font: nil)
        HStack {
            if let value = node.attribute("Value"), !value.isEmpty {
                LabeledRow(labelWords: text, valueWords: value) {
                    title
                } value: {
                    WholeWords(value)
                        .fontWeight(.regular)
                        .foregroundStyle(.secondary)
                }
            } else {
                title
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            Image(systemName: "chevron.forward")
                .font(.footnote.weight(.semibold))
                .foregroundStyle(.secondary)
                .accessibilityHidden(true)
        }
        .multilineTextAlignment(.leading)
        .padding(.horizontal, isListRow ? 0 : 6)
    }
}

private struct WatchiousIsInSectionPartKey: EnvironmentKey {
    static let defaultValue = false
}

extension EnvironmentValues {
    // Whether a view is in a section's header or footer, whose font a Label without a Style has.
    var watchiousIsInSectionPart: Bool {
        get { self[WatchiousIsInSectionPartKey.self] }
        set { self[WatchiousIsInSectionPartKey.self] = newValue }
    }
}

extension UiNode {
    var isSectionPart: Bool {
        type == "SectionHeader" || type == "SectionFooter"
    }
}
