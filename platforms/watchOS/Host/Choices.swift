import SwiftUI

// A CheckBox (CheckBox.cs) or a RadioButton (RadioButton.cs). watchOS has neither a box nor a circle: as in the system's own lists, the row
// has a checkmark or nothing. With an OnClick it has two parts, of which only the one with the checkmark checks the row.
struct ChoiceNode: View {
    let node: UiNode
    let onClick: () -> Void
    let onToggled: (Bool) -> Void
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.appTheme) private var theme

    var body: some View {
        if isListRow {
            parts
        } else {
            parts
                .padding(.horizontal, hasText ? 12 : 0)
                .frame(minWidth: smallestSide, minHeight: smallestSide)
                .background {
                    FillView(
                        node: node, style: BackgroundStyle(of: node, in: theme) ?? .color(node.buttonFill(.automatic, in: theme)),
                        shape: RoundedRectangle(cornerRadius: smallestSide / 2, style: .continuous))
                }
        }
    }

    @ViewBuilder
    private var parts: some View {
        if hasTwoParts {
            HStack(spacing: 8) {
                Button(action: onClick) {
                    HStack(spacing: 0) {
                        text
                        Spacer(minLength: 0)
                    }
                    .frame(minHeight: isListRow ? nil : smallestSide)
                    .contentShape(TallerShape())
                }
                .buttonStyle(ChoiceButtonStyle())
                Rectangle()
                    .fill((node.textColor(in: theme) ?? .primary).opacity(0.25))
                    .frame(width: 1)
                    .accessibilityHidden(true)
                Button(action: check) {
                    mark
                        .frame(minWidth: 28, minHeight: isListRow ? 28 : smallestSide)
                        .contentShape(TallerShape())
                }
                .buttonStyle(ChoiceButtonStyle())
                .modifier(ChoiceAccessibilityModifier(node: node, isChecked: isChecked, onToggled: onToggled))
            }
            .fixedSize(horizontal: false, vertical: true)
        } else if isListRow {
            // SwiftUI's own style takes a tap anywhere on the row.
            Button(action: check) {
                content
            }
            .modifier(ChoiceAccessibilityModifier(node: node, isChecked: isChecked, onToggled: onToggled))
        } else {
            Button(action: check) {
                content
                    .frame(minHeight: smallestSide)
                    .contentShape(Rectangle())
            }
            .buttonStyle(ChoiceButtonStyle())
            .modifier(ChoiceAccessibilityModifier(node: node, isChecked: isChecked, onToggled: onToggled))
        }
    }

    private var content: some View {
        HStack(spacing: 8) {
            if hasText {
                text
                Spacer(minLength: 0)
            }
            mark
        }
    }

    private var text: some View {
        let color = node.textColor(in: theme)
        return WholeWords(node.attribute("Text") ?? "")
            .multilineTextAlignment(.leading)
            .foregroundStyle(ifSet: color)
            .opacity(opacity(of: color))
    }

    // It keeps its place, so that the text isn't laid out anew.
    private var mark: some View {
        let color = node.textColor(in: theme) ?? theme.primary
        return Image(systemName: "checkmark")
            .fontWeight(.semibold)
            .foregroundStyle(ifSet: color)
            .opacity(isChecked ? opacity(of: color) : 0)
            .accessibilityHidden(true)
    }

    // SwiftUI's own style in a List dims only what has no color of its own.
    private func opacity(of color: Color?) -> Double {
        isListRow && !hasTwoParts && !isEnabled && color != nil ? disabledOpacity : 1
    }

    private var hasTwoParts: Bool {
        node.eventHandlerId("click") != nil
    }

    private var hasText: Bool {
        !(node.attribute("Text") ?? "").isEmpty
    }

    private var isChecked: Bool {
        node.attribute("IsChecked") == "true"
    }

    // The user can't take the choice of a RadioButton back.
    private func check() {
        onToggled(node.type == "RadioButton" || !isChecked)
    }

    private let smallestSide: CGFloat = 44
}

// Neither part of a row with two reacts to a tap on the other one, as they do with SwiftUI's own style
// (https://github.com/Kebechet/Watchious/issues/256).
private struct ChoiceButtonStyle: ButtonStyle {
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .opacity(isEnabled ? (configuration.isPressed ? 0.6 : 1) : disabledOpacity)
    }
}

// Also the row's space above and below its content.
private struct TallerShape: Shape {
    func path(in rect: CGRect) -> Path {
        Path(rect.insetBy(dx: 0, dy: -8))
    }
}

// VoiceOver says "on" or "off" for a CheckBox and "selected" for the chosen RadioButton.
private struct ChoiceAccessibilityModifier: ViewModifier {
    let node: UiNode
    let isChecked: Bool
    let onToggled: (Bool) -> Void

    @ViewBuilder
    func body(content: Content) -> some View {
        let name = node.attribute("Text") ?? ""
        if node.type == "CheckBox" {
            content.accessibilityRepresentation {
                Toggle(isOn: Binding(get: { isChecked }, set: onToggled)) {
                    Text(name)
                }
            }
        } else {
            content
                .accessibilityLabel(Text(name), isEnabled: !name.isEmpty)
                .accessibilityAddTraits(isChecked ? .isSelected : [])
        }
    }
}
