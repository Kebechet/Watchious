import SwiftUI
import WatchKit

// A TextField or an Editor. SwiftUI's own field on the watch shows one line and always draws its own shape and placeholder color. So one
// with a look of its own, and an Editor, are drawn here, and SwiftUI's field lies over them only to take the touches and to speak to
// VoiceOver.
struct TextFieldNode: View {
    let node: UiNode
    let store: WatchiousStore
    // The user's text, until C# had the time to answer it. SwiftUI's field reads its text right after it wrote one and writes what it
    // read, so C#'s text from before would take the user's back (https://github.com/Kebechet/Watchious/issues/233).
    @State private var typedText: String?
    @ScaledMetric(relativeTo: .body) private var dotSize = 10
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
        let background = BackgroundStyle(of: node, in: theme) ?? theme.surface.map { .color($0) }
        if isEditor {
            // The hidden lines keep its place while it has less text.
            ZStack(alignment: .topLeading) {
                Text("\n\n")
                    .hidden()
                shownText
            }
            .padding(.vertical, isListRow ? 0 : 12)
            .frame(maxWidth: .infinity, maxHeight: hasOwnHeight ? .infinity : nil, alignment: .topLeading)
            .overlay {
                // Its own text isn't where the drawn one is.
                invisibleInput
                    .foregroundStyle(.clear)
            }
            .clipped()
            .background {
                fill(background)
            }
        } else if background != nil || (!isListRow && hasOwnHeight) {
            shapedLike(invisibleInput)
                .clipped()
                .background {
                    fill(background)
                }
                .overlay(alignment: .leading) {
                    shownText
                        .lineLimit(1)
                }
        } else {
            input
        }
    }

    private var input: some View {
        Group {
            if node.attribute("IsPassword") == "true" {
                SecureField(placeholder, text: text)
            } else if isEditor {
                TextField(placeholder, text: text, axis: .vertical)
            } else {
                TextField(placeholder, text: text)
            }
        }
        .modifier(KeyboardModifier(keyboard: node.attribute("Keyboard")))
        .onSubmit {
            if let eventHandlerId = node.eventHandlerId("completed") {
                store.dispatch(eventHandlerId, "completed")
            }
        }
        // Not .allowsHitTesting: a List's row gives its field each tap anyway. SwiftUI doesn't dim a field that is off.
        .disabled(node.attribute("IsReadOnly") == "true")
    }

    // Just not transparent enough for SwiftUI to stop the touches and VoiceOver. Without the content shape a color behind it would take
    // the touches.
    private var invisibleInput: some View {
        input
            .opacity(0.02)
            .contentShape(Rectangle())
    }

    private var shownText: some View {
        let color = node.textColor(in: theme) ?? theme.onSurface ?? .white
        let text = text.wrappedValue
        let isDots = node.attribute("IsPassword") == "true" && !text.isEmpty
        return Text(isDots ? String(repeating: "●", count: text.count) : text.isEmpty ? placeholder : text)
            .font(isDots ? .system(size: dotSize) : nil)
            .tracking(isDots ? 2 : 0)
            .foregroundStyle(text.isEmpty ? color.opacity(0.6) : color)
            .padding(.horizontal, isListRow ? 0 : fieldCornerRadius)
            .opacity(isEnabled ? 1 : disabledOpacity)
            .allowsHitTesting(false)
            .accessibilityHidden(true)
    }

    @ViewBuilder
    private func fill(_ background: BackgroundStyle?) -> some View {
        if !isListRow {
            FillView(
                node: node,
                style: background ?? .color(.white.opacity(0.12)),
                shape: RoundedRectangle(cornerRadius: fieldCornerRadius, style: .continuous))
        }
    }

    // SwiftUI's own size for the field, unless it has a HeightRequest, which can be less.
    @ViewBuilder
    private func shapedLike(_ field: some View) -> some View {
        if hasOwnHeight {
            Color.clear
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .overlay {
                    field
                }
        } else {
            field
        }
    }

    private var isEditor: Bool {
        node.type == "Editor"
    }

    private var hasOwnHeight: Bool {
        node.number("HeightRequest") != nil
    }

    private var placeholder: String {
        node.attribute("Placeholder") ?? ""
    }

    private var text: Binding<String> {
        let maxLength = node.number("MaxLength").map { Int($0) } ?? .max
        return Binding(
            get: { typedText ?? node.attribute("Text") ?? "" },
            set: { newText in
                // SwiftUI writes the same text more than once.
                let oldText = typedText ?? node.attribute("Text") ?? ""
                guard newText != oldText, let eventHandlerId = node.eventHandlerId("changed") else {
                    return
                }
                let text = (isEditor ? newText.withLineBreaks(of: oldText) : newText)
                    .shortened(to: maxLength)
                if text != oldText {
                    typedText = text
                    store.dispatch(eventHandlerId, "changed", value: text)
                }
            }
        )
    }
}

// What the watch's input makes of it. ⚠️ Apple's documentation promises a number pad for .telephoneNumber, but watchOS 27.2 shows its letters
// first for every content type.
// https://developer.apple.com/documentation/watchkit/wkinterfacetextfield/settextcontenttype(_:)
private struct KeyboardModifier: ViewModifier {
    let keyboard: String?

    func body(content: Content) -> some View {
        let isDefault = keyboard == nil || keyboard == "Default"
        content
            .textContentType(contentType)
            .textInputAutocapitalization(isDefault ? nil : .never)
            .autocorrectionDisabled(!isDefault)
    }

    private var contentType: WKTextContentType? {
        switch keyboard {
        case "Telephone": .telephoneNumber
        case "Email": .emailAddress
        case "Url": .URL
        // "Plain", and "Numeric", which can have a decimal separator that a number pad has no key for.
        default: nil
        }
    }
}
