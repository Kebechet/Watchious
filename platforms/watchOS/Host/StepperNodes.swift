import SwiftUI

// SwiftUI's Slider draws one part of its bar for each step, which becomes a dotted line with many of them. Without steps its buttons and
// the crown change the value by amounts of their own: each change is then one step.
struct SliderNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme
    @Environment(\.pageCrown) private var crown

    var body: some View {
        let range = SteppedRange(of: node, "Minimum", "Maximum", "Step")
        let background = BackgroundStyle(of: node, in: theme)
        SteppedValueView(node: node, store: store, minimum: range.minimum) { value in
            slider(value, range)
                // SwiftUI doesn't draw another number of parts.
                .id(range.count)
                .modifier(CrownFocus(node: node, value: value, settings: settings(range), isTakenWithTouch: false))
                .disabled(range.isEmpty)
                .accessibilityValue(Text(value.wrappedValue, format: .number))
        }
        .background {
            if let background {
                FillView(node: node, style: background, shape: Rectangle())
            }
        }
        // The corners of SwiftUI's own shape depend on the watch: these are the roundest of them (Apple Watch Ultra).
        .clipShape(RoundedRectangle(cornerRadius: background == nil ? 0 : 16, style: .continuous))
    }

    @ViewBuilder
    private func slider(_ value: Binding<Double>, _ range: SteppedRange) -> some View {
        if range.count <= 20 {
            Slider(
                value: Binding(
                    get: { value.wrappedValue },
                    set: { newValue in
                        if newValue != value.wrappedValue {
                            value.wrappedValue = range.value(from: value.wrappedValue, toward: newValue)
                            crown?.give(to: node)
                        }
                    }),
                in: range.bounds,
                step: range.step)
        } else {
            Slider(
                value: Binding(
                    get: { value.wrappedValue },
                    set: { newValue in
                        if newValue != value.wrappedValue {
                            value.wrappedValue = range.value(newValue > value.wrappedValue ? 1 : -1, from: value.wrappedValue)
                            crown?.give(to: node)
                        }
                    }),
                in: range.bounds)
        }
    }
}

// So that a turn or two goes over all of the range.
private func settings(_ range: SteppedRange) -> CrownSettings {
    CrownSettings(range: range, sensitivity: range.count > 40 ? .high : .medium)
}

struct StepperNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme
    @Environment(\.pageCrown) private var crown
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        let range = SteppedRange(of: node, "Minimum", "Maximum", "Increment")
        SteppedValueView(node: node, store: store, minimum: range.minimum) { value in
            Stepper(
                value: Binding(
                    get: { value.wrappedValue },
                    set: { newValue in
                        if newValue != value.wrappedValue {
                            value.wrappedValue = range.value(from: value.wrappedValue, toward: newValue)
                        }
                        crown?.give(to: node)
                    }),
                in: range.bounds,
                step: range.step
            ) {
                label(value.wrappedValue)
                    // SwiftUI dims only its buttons.
                    .opacity(isEnabled ? 1 : disabledOpacity)
            }
            .modifier(CrownFocus(node: node, value: value, settings: settings(range), isTakenWithTouch: false))
            .disabled(range.isEmpty)
        }
    }

    @ViewBuilder
    private func label(_ value: Double) -> some View {
        if node.placedChildren.isEmpty {
            Text(value, format: .number)
                .foregroundStyle(node.textColor(in: theme).map { AnyShapeStyle($0) } ?? AnyShapeStyle(.foreground))
                .lineLimit(1)
                .minimumScaleFactor(0.3)
        } else {
            StackLayout(spacing: nil, fillsWidth: false) {
                ForEach(node.placedChildren) { child in
                    NodeView(node: child, store: store)
                }
            }
            .environment(\.watchiousLayoutParent, .stack)
            .font(.body)
        }
    }
}
