import SwiftUI

// Grows with the text size.
private let wheelHeight: CGFloat = 80

// A Picker (Picker.cs): a wheel, or a row that opens the options.
struct PickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.pageCrown) private var crown
    @Environment(\.watchiousIsInList) private var isInList
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.appTheme) private var theme
    @ScaledMetric(relativeTo: .body) private var height: CGFloat = wheelHeight

    var body: some View {
        let items = self.items
        let selection = selection(count: items.count)
        let selected = items.isEmpty ? "" : items[selection.wrappedValue]
        let title = node.attribute("Text") ?? ""
        let color = node.textColor(in: theme)
        let options = ForEach(items.indices, id: \.self) { index in
            // A wheel cuts a text that is wider than it, such as "27.5" in the narrow wheels of a group.
            Text(items[index])
                .lineLimit(isRow ? nil : 1)
                .minimumScaleFactor(isRow ? 1 : 0.5)
                .tag(index)
        }
        if isRow {
            // The row takes a color only from its own texts, and dims only those without one.
            let opacity = isEnabled || color == nil ? 1 : disabledOpacity
            Picker(selection: selection) {
                options
            } label: {
                Text(title.isEmpty ? selected : title)
                    .foregroundStyle(ifSet: color)
                    .opacity(opacity)
            } currentValueLabel: {
                if !title.isEmpty {
                    Text(selected)
                        .foregroundStyle(ifSet: color?.opacity(0.6))
                        .opacity(opacity)
                }
            }
            .pickerStyle(.navigationLink)
            // A Description takes the place of all its texts, also of the chosen one.
            .accessibilityValue(Text(selected), isEnabled: !selected.isEmpty && node.attribute("Description") != nil)
            .modifier(OwnPlatter(node: node, background: isListRow ? nil : BackgroundStyle(of: node, in: theme)))
        } else {
            // A wheel the crown turns under its title, as on Wear OS. SwiftUI's wheel shows the title only while it
            // has the crown, and a stack gives it almost no height of its own: the choices were a thin bar.
            VStack(spacing: 2) {
                if !title.isEmpty {
                    WholeWords(title)
                        // The wheel says it.
                        .accessibilityHidden(true)
                }
                SteppedValueView(
                    node: node, store: store, sentValue: Double(selection.wrappedValue), eventName: "selected", text: { String(Int($0)) }
                ) { value in
                    Picker(title, selection: Binding(
                        get: { min(Int(value.wrappedValue), max(items.count - 1, 0)) },
                        set: { index in
                            PageCrown.log("wheel \(node.id) writes \(index) value \(value.wrappedValue)")
                            if Double(index) != value.wrappedValue {
                                value.wrappedValue = Double(index)
                                crown?.give(to: node)
                            }
                        }
                    )) {
                        options
                    }
                    .pickerStyle(.wheel)
                    .labelsHidden()
                    .modifier(CrownFocus(node: node, value: value, settings: CrownSettings(
                        range: SteppedRange(minimum: 0, maximum: Double(max(items.count - 1, 0)), step: 1))))
                }
                .overlay {
                    // SwiftUI's own frame of a wheel that has the crown.
                    if crown?.owner === node {
                        RoundedRectangle(cornerRadius: 13, style: .continuous)
                            .strokeBorder(.green, lineWidth: 1.5)
                            .allowsHitTesting(false)
                    }
                }
                .frame(height: node.number("HeightRequest") == nil ? height : nil)
            }
            .foregroundStyle(ifSet: color)
        }
    }

    private var isRow: Bool {
        guard node.parent?.type != "PickerGroup" else {
            return false
        }
        switch node.attribute("Style") {
        case "NavigationLink":
            return true
        case "Wheel":
            return false
        case "Automatic", nil:
            return isInList
        case let style?:
            reportUnknownValue(style, of: "Style", on: node.type)
            return isInList
        }
    }

    private var items: [String] {
        guard let items = node.attribute("Items"), !items.isEmpty else {
            return []
        }
        return items.components(separatedBy: "\n")
    }

    private func selection(count: Int) -> Binding<Int> {
        Binding(
            get: { min(max(Int(node.attribute("SelectedIndex") ?? "") ?? 0, 0), max(count - 1, 0)) },
            set: { index in
                guard let eventHandlerId = node.eventHandlerId("selected") else {
                    return
                }
                store.dispatch(eventHandlerId, "selected", value: String(index))
            }
        )
    }
}

// SwiftUI draws its own light shape of a row over the color that is behind it, also with a tint. A clear one leaves only the color.
private struct OwnPlatter: ViewModifier {
    let node: UiNode
    let background: BackgroundStyle?

    func body(content: Content) -> some View {
        if let background {
            content
                .buttonStyle(.bordered)
                .tint(.clear)
                .background {
                    FillView(node: node, style: background, shape: Capsule(style: .continuous))
                }
        } else {
            content
        }
    }
}

// Wheels that share the width equally, and what is between them (PickerGroup.cs).
struct PickerGroupNode: View {
    let node: UiNode
    let store: WatchiousStore
    @ScaledMetric(relativeTo: .body) private var height: CGFloat = wheelHeight

    var body: some View {
        // Their texts may take a different number of lines.
        HStack(alignment: .bottom, spacing: 2) {
            ForEach(node.placedChildren) { child in
                if child.type == "Picker" {
                    NodeView(node: child, store: store)
                        .frame(maxWidth: .infinity)
                } else {
                    NodeView(node: child, store: store)
                        .frame(height: height)
                }
            }
        }
        .environment(\.watchiousLayoutParent, .row)
    }
}
