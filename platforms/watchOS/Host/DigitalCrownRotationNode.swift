import SwiftUI

// SwiftUI's digitalCrownRotation on the content, which takes the crown once it is focused (touched, on a screen that
// scrolls).
struct DigitalCrownRotationNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let range = SteppedRange(of: node, "From", "Through", "By")
        SteppedValueView(node: node, store: store, minimum: range.minimum) { value in
            StackLayout(spacing: nil, fillsWidth: node.stackFillsWidth(in: parent)) {
                ForEach(node.placedChildren) { child in
                    NodeView(node: child, store: store)
                }
            }
            .environment(\.watchiousLayoutParent, .stack)
            .containerPadding(node)
            .focusable()
            .digitalCrownRotation(value, from: range.minimum, through: range.maximum, by: range.step)
            .accessibilityElement(children: .combine)
            // A large number in it isn't the page's heading.
            .accessibilityRemoveTraits(.isHeader)
            // VoiceOver turns it like a slider.
            .accessibilityValue(Text(value.wrappedValue, format: .number))
            .accessibilityAdjustableAction { direction in
                value.wrappedValue = range.value(direction == .increment ? 1 : -1, from: value.wrappedValue)
            }
        }
    }
}
