import SwiftUI

// A List's rows and its sections (Section.cs). SwiftUI makes only the rows on the screen, also with sections among them.
struct ListRows: View {
    let nodes: [UiNode]
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        ForEach(nodes.filter { $0.type != "Spacer" }) { row in
            if row.type == "Section" {
                Section {
                    ListRows(nodes: row.placedChildren.filter { !$0.isSectionPart }, store: store)
                } header: {
                    part("SectionHeader", of: row)
                } footer: {
                    part("SectionFooter", of: row)
                }
                .disabled(row.attribute("IsEnabled") == "false")
            } else {
                NodeView(node: row, store: store)
                    .foregroundStyle(theme.onSurface.map { AnyShapeStyle($0) } ?? AnyShapeStyle(.foreground))
                    .listRowBackground(ListRowBackground(row: row))
                    // It has the shape of a row itself.
                    .listRowInsets(row.type == "Slider" ? EdgeInsets() : nil)
            }
        }
    }

    @ViewBuilder
    private func part(_ type: String, of section: UiNode) -> some View {
        if let part = section.placedChildren.first(where: { $0.type == type }) {
            SectionPartView(node: part, store: store)
        }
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
        LabeledContent {
            Group {
                if let value = node.attribute("Value") {
                    Text(value)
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
        } label: {
            Text(node.attribute("Text") ?? "")
        }
        .foregroundStyle(ifSet: node.textColor(in: theme))
    }
}

// What is in the button of a NavigationLink. SwiftUI's own shows no chevron on a watch.
struct NavigationLinkLabel: View {
    let node: UiNode
    @Environment(\.watchiousIsListRow) private var isListRow

    var body: some View {
        let title = StyledText(text: Text(node.attribute("Text") ?? ""), node: node, font: nil)
        HStack {
            if let value = node.attribute("Value"), !value.isEmpty {
                LabeledContent {
                    Text(value)
                        .fontWeight(.regular)
                        .foregroundStyle(.secondary)
                } label: {
                    title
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
