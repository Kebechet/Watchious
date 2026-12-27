import SwiftUI

// The controls with a shape of their own, which their Background fills (UiNode.drawsOwnBackground). SwiftUI's own Button and TextField
// also have a smallest height, so with a HeightRequest their shape is drawn here too, in SwiftUI's color for it, and so is a TextField
// on the theme's Surface, which SwiftUI doesn't know. In a List the row is their shape (ListNodeView).

let fieldCornerRadius: CGFloat = 13
let disabledOpacity = 0.4

// A background in a control's shape, dimmed with the control.
struct FillView<S: Shape>: View {
    let node: UiNode
    let style: BackgroundStyle
    let shape: S
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.canMove) private var canMove

    var body: some View {
        let isDimmed = node.drawsOwnBackground && (!isEnabled || node.attribute("IsEnabled") == "false")
        ZStack {
            BackgroundView(style: style)
        }
            // A List's row is behind the control, and not part of it.
            .animation(canMove ? node.animation() : nil, value: style)
            .clipShape(shape)
            .opacity(isDimmed ? disabledOpacity : 1)
    }
}

struct ToggleNode: View {
    let node: UiNode
    let isOn: Binding<Bool>
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.appTheme) private var theme

    var body: some View {
        let background = isListRow ? nil : BackgroundStyle(of: node, in: theme)
        if let background, hasText {
            toggle
                .padding(.horizontal, fieldCornerRadius)
                .frame(minHeight: 44)
                .background {
                    FillView(node: node, style: background, shape: RoundedRectangle(cornerRadius: fieldCornerRadius, style: .continuous))
                }
        } else if let background {
            toggle
                .padding(6)
                .background {
                    FillView(node: node, style: background, shape: Capsule(style: .continuous))
                }
        } else {
            toggle
        }
    }

    private var hasText: Bool {
        !(node.attribute("Text") ?? "").isEmpty
    }

    @ViewBuilder
    private var toggle: some View {
        if hasText {
            Toggle(isOn: isOn) {
                WholeWords(node.attribute("Text") ?? "")
                    .foregroundStyle(ifSet: node.textColor(in: theme))
            }
        } else {
            Toggle(isOn: isOn) {
                EmptyView()
            }
            .labelsHidden()
        }
    }
}
