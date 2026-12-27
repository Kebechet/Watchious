import SwiftUI

// A Button, a NavigationLink, which is one with a chevron, and an IconButton, which is round.
struct ButtonNode: View {
    let node: UiNode
    let onClick: () -> Void
    // In a DatePicker, TimePicker or DurationPicker, which are one too.
    var chosen: String?
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.watchiousIsInList) private var isInList
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.appTheme) private var theme

    var body: some View {
        // SwiftUI puts what is narrower than its List's row at the start of it.
        button
            .frame(maxWidth: isListRow && node.isSmallButton && !node.keepsOwnWidth ? .infinity : nil)
    }

    @ViewBuilder
    private var button: some View {
        let isRow = isListRow && !node.isSmallButton
        let look = ButtonLook(of: node)
        let background = BackgroundStyle(of: node, in: theme)
        let hasOwnSize = node.number("HeightRequest") != nil || (node.type == "IconButton" && node.number("WidthRequest") != nil)
        let isDrawnHere = !isRow && (background != nil || hasOwnSize)
        let color = textColor(look, isRow: isRow, isDrawnHere: isDrawnHere)
        let text = label(isRow: isRow)
            .foregroundStyle(ifSet: color)
        if !isDrawnHere {
            // SwiftUI dims only its own color, and what is in a List's row has one from the row (ListRows).
            let hasOwnColor = color != nil || (isInList && !isListRow)
            Button(role: node.buttonRole, action: onClick) {
                text
                    .opacity(isEnabled || !hasOwnColor ? 1 : disabledOpacity)
                    .modifier(PlainButtonSize(isUsed: look == .plain && !isRow, node: node, fillsWidth: parent != .row))
            }
            .modifier(ButtonLookModifier(look: look, isRow: isRow))
            .tint(ifSet: node.buttonRole == .destructive ? theme.color("Error") : nil)
            .modifier(ButtonShapeModifier(node: node, isRow: isRow))
        } else if let background, !hasOwnSize {
            Button(action: onClick) {
                text
                    .opacity(isEnabled ? 1 : disabledOpacity)
            }
            .buttonStyle(.bordered)
            .tint(.clear)
            .modifier(ButtonShapeModifier(node: node, isRow: isRow))
            .background {
                if node.type == "IconButton" {
                    FillView(node: node, style: background, shape: Circle())
                } else {
                    FillView(node: node, style: background, shape: Capsule(style: .continuous))
                }
            }
        } else {
            Button(action: onClick) {
                text
                    .fontWeight(.medium)
                    .padding(.horizontal, node.type == "IconButton" ? 0 : 12)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .background {
                        FillView(node: node, style: background ?? .color(node.buttonFill(look, in: theme)), shape: Capsule(style: .continuous))
                    }
                    .modifier(SquareModifier(isSquare: node.type == "IconButton" && [node.number("WidthRequest"), node.number("HeightRequest")].contains(nil)))
            }
            .buttonStyle(.plain)
        }
    }

    // Nil is SwiftUI's own.
    private func textColor(_ look: ButtonLook, isRow: Bool, isDrawnHere: Bool) -> Color? {
        if let color = node.textColor(in: theme) {
            return color
        }
        let isDestructive = node.buttonRole == .destructive
        if look == .filled {
            if isDestructive {
                return theme.color("OnError")
            }
            return theme.primary == nil ? (isRow || isDrawnHere ? .white : nil) : theme.color("OnPrimary")
        }
        if isDestructive {
            // SwiftUI gives it the tint's color, but not in a List nor in a plain button.
            return isInList || isDrawnHere || look == .plain ? theme.color("Error") : nil
        }
        return isDrawnHere ? theme.primary : nil
    }

    @ViewBuilder
    private func label(isRow: Bool) -> some View {
        let symbolName = node.symbolName
        let text = node.attribute("Text") ?? ""
        switch node.type {
        case "NavigationLink":
            NavigationLinkLabel(node: node)
        case "IconButton":
            if let symbolName {
                SymbolImage(name: symbolName)
                    .font(iconFont)
            }
        case "DatePicker", "TimePicker", "DurationPicker":
            let chosen = chosen ?? ""
            ButtonTexts(node: node, text: text.isEmpty ? chosen : text, secondaryText: text.isEmpty ? "" : chosen, alignment: isRow ? .leading : .center)
        default:
            let secondaryText = node.isCompactButton ? "" : node.attribute("SecondaryText") ?? ""
            if let symbolName, text.isEmpty, secondaryText.isEmpty {
                SymbolImage(name: symbolName)
            } else if let symbolName {
                Label {
                    ButtonTexts(node: node, text: text, secondaryText: secondaryText, alignment: .leading)
                } icon: {
                    SymbolImage(name: symbolName)
                }
                .modifier(LargeTextLabelModifier())
            } else {
                ButtonTexts(node: node, text: text, secondaryText: secondaryText, alignment: isRow ? .leading : .center)
            }
        }
    }

    // In one of its own size it has the part of it that it has in SwiftUI's.
    private var iconFont: Font? {
        let sides = [node.number("WidthRequest"), node.number("HeightRequest")].compactMap { $0 }
        return sides.min().map { .system(size: $0 * 0.36, weight: .medium) }
    }
}

enum ButtonLook {
    case automatic, filled, tonal, plain

    init(of node: UiNode) {
        switch node.attribute("Style") {
        case "Automatic", nil:
            self = .automatic
        case "Filled":
            self = .filled
        // watchOS has no button with only an outline.
        case "Tonal", "Outlined":
            self = .tonal
        case "Plain":
            self = .plain
        case let style?:
            reportUnknownValue(style, of: "Style", on: node.type)
            self = .automatic
        }
    }
}

extension UiNode {
    var buttonRole: ButtonRole? {
        switch attribute("Role") {
        case "Destructive":
            return .destructive
        case "Cancel":
            return .cancel
        case nil:
            return nil
        case let role?:
            reportUnknownValue(role, of: "Role", on: type)
            return nil
        }
    }

    var isCompactButton: Bool {
        switch attribute("Size") {
        case "Compact":
            return true
        case nil:
            return false
        case let size?:
            reportUnknownValue(size, of: "Size", on: type)
            return false
        }
    }

    // It has its own shape in a List too, where another button is the row.
    var isSmallButton: Bool {
        type == "IconButton" || (type == "Button" && isCompactButton)
    }

    // The color of a shape that SwiftUI doesn't draw, as it would.
    func buttonFill(_ look: ButtonLook, in theme: AppTheme) -> Color {
        let tint = buttonRole == .destructive ? theme.color("Error") : theme.primary
        switch look {
        case .filled:
            return tint ?? .white.opacity(0.5)
        case .automatic, .tonal:
            return tint?.opacity(0.25) ?? .white.opacity(0.28)
        case .plain:
            return .clear
        }
    }
}

// With the largest texts, SwiftUI's label in a List puts the lines of a text around the icon, and cuts off one that isn't just a Text.
private struct LargeTextLabelModifier: ViewModifier {
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.watchiousIsInList) private var isInList

    @ViewBuilder
    func body(content: Content) -> some View {
        if isInList, textSize.isAccessibilitySize {
            content.labelStyle(IconBesideTextStyle())
        } else {
            content
        }
    }
}

private struct IconBesideTextStyle: LabelStyle {
    // As wide as each of the other rows' icons.
    @ScaledMetric(relativeTo: .body) private var iconWidth: CGFloat = 18

    func makeBody(configuration: Configuration) -> some View {
        HStack(spacing: 8) {
            configuration.icon
                .frame(minWidth: iconWidth)
            configuration.title
        }
    }
}

private struct ButtonTexts: View {
    let node: UiNode
    let text: String
    let secondaryText: String
    let alignment: HorizontalAlignment

    var body: some View {
        let title = StyledText(text: MeasuredText(text), node: node, font: nil)
            .modifier(CompactTextModifier(isUsed: node.isCompactButton))
        Group {
            if secondaryText.isEmpty {
                title
            } else {
                VStack(alignment: alignment, spacing: 0) {
                    title
                    WholeWords(secondaryText)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
            }
        }
        .multilineTextAlignment(alignment == .leading ? .leading : .center)
    }
}

// One line, as in Material's compact button, and beside others rather a little smaller than cut off.
private struct CompactTextModifier: ViewModifier {
    let isUsed: Bool

    func body(content: Content) -> some View {
        if isUsed {
            content
                .lineLimit(1)
                .minimumScaleFactor(smallestScale(of: WholeWords.bodyPoints))
        } else {
            content
        }
    }
}

private struct ButtonLookModifier: ViewModifier {
    let look: ButtonLook
    let isRow: Bool
    @Environment(\.watchiousIsInList) private var isInList

    func body(content: Content) -> some View {
        if isRow {
            // The row has its look (ListRowBackground).
            content
        } else {
            switch look {
            case .filled:
                content.buttonStyle(.borderedProminent)
            case .plain:
                content.buttonStyle(.plain)
            // SwiftUI's automatic style makes a button in a List part of its row: it has no shape there, and a tap on the row runs all of
            // its buttons. That is right only for a button that is the row (https://github.com/Kebechet/Watchious/issues/256).
            case .automatic where !isInList:
                content
            case .automatic, .tonal:
                content.buttonStyle(.bordered)
            }
        }
    }
}

private struct ButtonShapeModifier: ViewModifier {
    let node: UiNode
    let isRow: Bool

    func body(content: Content) -> some View {
        content
            .buttonBorderShape(node.type == "IconButton" ? .circle : .automatic)
            // On a watch small is as high as regular.
            .controlSize(node.isCompactButton && !isRow ? .mini : .regular)
    }
}

// SwiftUI's plain button is only as large as its text, which is hard to hit.
private struct PlainButtonSize: ViewModifier {
    let isUsed: Bool
    let node: UiNode
    let fillsWidth: Bool

    func body(content: Content) -> some View {
        if isUsed {
            let height: CGFloat = node.isCompactButton ? 28 : 44
            content
                .padding(.horizontal, node.type == "IconButton" ? 0 : 12)
                .frame(minWidth: height, maxWidth: fillsWidth && !node.isSmallButton ? .infinity : nil, minHeight: height)
                .contentShape(Rectangle())
        } else {
            content
        }
    }
}

private struct SquareModifier: ViewModifier {
    let isSquare: Bool

    func body(content: Content) -> some View {
        if isSquare {
            content.aspectRatio(1, contentMode: .fit)
        } else {
            content
        }
    }
}

private extension View {
    // A nil tint would take away the theme's.
    @ViewBuilder
    func tint(ifSet color: Color?) -> some View {
        if let color {
            tint(color)
        } else {
            self
        }
    }
}
