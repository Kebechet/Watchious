import SwiftUI

// The controls with a shape of their own, which their Background fills (UiNode.drawsOwnBackground). SwiftUI's own Button and TextField
// also have a smallest height, so with a HeightRequest their shape is drawn here too, in SwiftUI's color for it, and so is a TextField
// on the theme's Surface, which SwiftUI doesn't know. In a List the row is their shape (ListNodeView).

private let fieldCornerRadius: CGFloat = 13
let disabledOpacity = 0.4

// A background in a control's shape, dimmed with the control.
struct FillView<S: Shape>: View {
    let node: UiNode
    let style: BackgroundStyle
    let shape: S
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.canMove) private var canMove

    var body: some View {
        let isDimmed = !isEnabled || node.attribute("IsEnabled") == "false"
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
                Text(node.attribute("Text") ?? "")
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

struct TextFieldNode: View {
    let node: UiNode
    let store: WatchiousStore
    // The user's text, until C# had the time to answer it. SwiftUI's field reads its text right after it wrote one and writes what it
    // read, so C#'s text from before would take the user's back (https://github.com/Kebechet/Watchious/issues/233).
    @State private var typedText: String?
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.appTheme) private var theme

    var body: some View {
        field
            .task(id: typedText) {
                do {
                    try await Task.sleep(for: .seconds(0.5))
                } catch {
                    return
                }
                typedText = nil
            }
    }

    @ViewBuilder
    private var field: some View {
        let placeholder = node.attribute("Placeholder") ?? ""
        let textField = TextField(placeholder, text: text)
        let background = BackgroundStyle(of: node, in: theme) ?? theme.surface.map { .color($0) }
        if background != nil || (!isListRow && node.number("HeightRequest") != nil) {
            // SwiftUI always draws its own shape and placeholder color on top. So its field only takes the touches and speaks to
            // VoiceOver, just not transparent enough for SwiftUI to stop both. Without the content shape a color behind it would
            // take the touches.
            shapedLike(textField.opacity(0.02).contentShape(Rectangle()))
                .clipped()
                .background {
                    if !isListRow {
                        FillView(
                            node: node,
                            style: background ?? .color(.white.opacity(0.12)),
                            shape: RoundedRectangle(cornerRadius: fieldCornerRadius, style: .continuous))
                    }
                }
                .overlay(alignment: .leading) {
                    let color = node.textColor(in: theme) ?? theme.onSurface ?? .white
                    Text(text.wrappedValue.isEmpty ? placeholder : text.wrappedValue)
                        .foregroundStyle(text.wrappedValue.isEmpty ? color.opacity(0.6) : color)
                        .lineLimit(1)
                        .padding(.horizontal, isListRow ? 0 : fieldCornerRadius)
                        .opacity(isEnabled ? 1 : disabledOpacity)
                        .allowsHitTesting(false)
                        .accessibilityHidden(true)
                }
        } else {
            textField
        }
    }

    // SwiftUI's own size for the field, unless it has a HeightRequest, which can be less.
    @ViewBuilder
    private func shapedLike(_ field: some View) -> some View {
        if node.number("HeightRequest") == nil {
            field
        } else {
            Color.clear
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .overlay {
                    field
                }
        }
    }

    private var text: Binding<String> {
        Binding(
            get: { typedText ?? node.attribute("Text") ?? "" },
            set: { text in
                // SwiftUI writes the same text more than once.
                guard text != typedText ?? node.attribute("Text") ?? "", let eventHandlerId = node.eventHandlerId("changed") else {
                    return
                }
                typedText = text
                store.dispatch(eventHandlerId, "changed", value: text)
            }
        )
    }
}
