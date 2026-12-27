import SwiftUI

// A control with IsPlaceholder, which stands for what the page still loads. SwiftUI draws blocks in place of its texts, icons and
// pictures (ViewPropertiesModifier), and leaves the controls that draw themselves as they are, with a made-up value.

extension UiNode {
    var isPlaceholder: Bool {
        attribute("IsPlaceholder") == "true"
    }

    // One block stands for all that is in them.
    fileprivate var isWholeBlock: Bool {
        ["Gauge", "ProgressView", "Slider", "Stepper", "Picker", "NativeView", "Shape", "GraphicsView", "Chart"].contains(type)
    }
}

struct WholePlaceholderModifier: ViewModifier {
    let node: UiNode
    @Environment(\.redactionReasons) private var redactionReasons

    func body(content: Content) -> some View {
        let isPlaceholder = redactionReasons.contains(.placeholder)
        let isBlock = isPlaceholder && node.isWholeBlock
        content
            // A List's row is touched also beside the control. A button would be dimmed by it, so NodeView ignores its touches instead.
            .disabled(isPlaceholder && (node.isWholeBlock || node.type == "TextField" || node.type == "Editor"))
            .opacity(isBlock ? 0 : 1)
            .overlay {
                if isBlock {
                    PlaceholderBlock()
                }
            }
    }
}

struct PlaceholderBlock: View {
    var body: some View {
        BlockShape()
            .fill(Color.primary.opacity(0.2))
    }
}

// Round for a ring.
private struct BlockShape: Shape {
    func path(in rect: CGRect) -> Path {
        abs(rect.width - rect.height) < 0.5
            ? Path(ellipseIn: rect)
            : Path(roundedRect: rect, cornerRadius: min(min(rect.width, rect.height) / 2, 8))
    }
}
