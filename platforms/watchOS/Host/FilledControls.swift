import SwiftUI

// The controls with a shape of their own, which their Background fills (UiNode.drawsOwnBackground). SwiftUI's own Button and TextField
// also have a smallest height, so with a HeightRequest their shape is drawn here too, in SwiftUI's color for it. In a List the row is
// their shape (ListNodeView).

private let fieldCornerRadius: CGFloat = 13
private let disabledOpacity = 0.4

// A Background that is shown in a control's shape, dimmed with the control.
struct FillView<S: Shape>: View {
    let node: UiNode
    let shape: S
    var plainColor = Color.clear
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        let isDimmed = !isEnabled || node.attribute("IsEnabled") == "false"
        BackgroundView(style: BackgroundStyle(of: node) ?? .color(plainColor))
            .clipShape(shape)
            .opacity(isDimmed ? disabledOpacity : 1)
    }
}

extension UiNode {
    var hasBackground: Bool {
        BackgroundStyle(of: self) != nil
    }
}

struct ButtonNode: View {
    let node: UiNode
    let onClick: () -> Void
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.watchiousIsListRow) private var isListRow

    var body: some View {
        let text = Text(node.attribute("Text") ?? "")
        if isListRow || (!node.hasBackground && node.number("HeightRequest") == nil) {
            Button(action: onClick) {
                text.foregroundStyle(ifSet: node.textColor)
            }
        } else if node.number("HeightRequest") == nil {
            Button(action: onClick) {
                text.foregroundStyle(ifSet: node.textColor)
                    .opacity(isEnabled ? 1 : disabledOpacity)
            }
            .tint(.clear)
            .background {
                FillView(node: node, shape: Capsule(style: .continuous))
            }
        } else {
            Button(action: onClick) {
                text.foregroundStyle(ifSet: node.textColor)
                    .fontWeight(.medium)
                    .padding(.horizontal, 12)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .background {
                        FillView(node: node, shape: Capsule(style: .continuous), plainColor: .white.opacity(0.28))
                    }
            }
            .buttonStyle(.plain)
        }
    }
}

struct ToggleNode: View {
    let node: UiNode
    let isOn: Binding<Bool>
    @Environment(\.watchiousIsListRow) private var isListRow

    var body: some View {
        if isListRow || !node.hasBackground {
            toggle
        } else if hasText {
            toggle
                .padding(.horizontal, fieldCornerRadius)
                .frame(minHeight: 44)
                .background {
                    FillView(node: node, shape: RoundedRectangle(cornerRadius: fieldCornerRadius, style: .continuous))
                }
        } else {
            toggle
                .padding(6)
                .background {
                    FillView(node: node, shape: Capsule(style: .continuous))
                }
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
                    .foregroundStyle(ifSet: node.textColor)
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
        if node.hasBackground || (!isListRow && node.number("HeightRequest") != nil) {
            // SwiftUI always draws its own shape and placeholder color on top. So its field only takes the touches and speaks to
            // VoiceOver, just not transparent enough for SwiftUI to stop both. Without the content shape a color behind it would
            // take the touches.
            shapedLike(textField.opacity(0.02).contentShape(Rectangle()))
                .clipped()
                .background {
                    if !isListRow {
                        FillView(node: node, shape: RoundedRectangle(cornerRadius: fieldCornerRadius, style: .continuous), plainColor: .white.opacity(0.12))
                    }
                }
                .overlay(alignment: .leading) {
                    let color = node.textColor ?? .white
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

private extension View {
    // Without a color SwiftUI keeps its own, which it dims in a disabled control.
    @ViewBuilder
    func foregroundStyle(ifSet color: Color?) -> some View {
        if let color {
            foregroundStyle(color)
        } else {
            self
        }
    }
}
