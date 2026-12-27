import SwiftUI

// The text of a Label and a Button (TextControl.cs).

struct LabelNode: View {
    let node: UiNode
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.watchiousIsInSectionPart) private var isInSectionPart
    @Environment(\.appTheme) private var theme
    @Environment(\.isLuminanceReduced) private var isLuminanceReduced
    @Environment(\.canMove) private var canMove

    var body: some View {
        // As in MAUI, a text with an alignment of its own has the whole width to align in.
        let spansWidth = parent != .row && node.attribute("HorizontalTextAlignment") != nil && !node.keepsOwnWidth
        let alignment = node.textAlignment(isLeading: isListRow || isInSectionPart || parent == .card)
        shownText
            .foregroundStyle(ifSet: node.textColor(in: theme))
            .multilineTextAlignment(alignment == .leading ? .leading : alignment == .trailing ? .trailing : .center)
            .frame(maxWidth: spansWidth ? .infinity : nil, alignment: Alignment(horizontal: alignment, vertical: .center))
    }

    @ViewBuilder
    private var shownText: some View {
        let style = node.attribute("Style")
        let isAsAround = isInSectionPart && style == "Body"
        // SwiftUI doesn't tell the size of a section's header or footer, which one of the app's own fonts needs.
        let font = isAsAround ? (node.attribute("FontFamily") == nil ? nil : .sectionPart) : TextFont(named: style)
        let hasRollingDigits = node.hasRollingDigits
        if hasRollingDigits, canMove, let interval = node.timerInterval {
            RollingTimer(interval: interval, countsDown: node.countsDown) { text, seconds in
                StyledText(text: MeasuredText(onOneLine: text), node: node, font: font, number: seconds)
            }
        } else {
            let text = node.shownText(isAmbient: isLuminanceReduced)
            StyledText(
                text: hasRollingDigits ? text.map { $0.monospacedDigit() } : text, node: node, font: font,
                number: hasRollingDigits ? number(in: node.joinedText) : nil)
        }
    }
}

struct StyledText: View {
    let text: MeasuredText
    let node: UiNode
    // Nil is the one around it.
    let font: TextFont?
    // Of a Label whose digits roll.
    var number: Double?
    @Environment(\.appTheme) private var theme
    // What a point becomes at the text size the user picked. As with Apple's styles, a large text grows less.
    @ScaledMetric(relativeTo: .body) private var hundredPoints: CGFloat = 100
    @ScaledMetric(relativeTo: .largeTitle) private var hundredLargePoints: CGFloat = 100

    var body: some View {
        let attributes = node.flags("FontAttributes", known: ["Bold", "Italic"])
        let decorations = node.flags("TextDecorations", known: ["Underline", "Strikethrough"])
        // A nil font would be SwiftUI's default instead of the one around it.
        let styled = (shownFont.map { font in text.map { $0.font(font) } } ?? text).map { $0.shown(by: node) }
        Group {
            // A Button has a limit of its own.
            if let maxLines = node.maxLines {
                styled.text.lineLimit(maxLines)
            } else {
                WholeWords(styled, points: points)
            }
        }
        // bold() would lose to the weight that a Button gives its text.
        .fontWeight(attributes.contains("Bold") ? .bold : nil)
        .italic(attributes.contains("Italic"))
        .underline(decorations.contains("Underline"))
        .strikethrough(decorations.contains("Strikethrough"))
        .truncationMode(node.truncationMode)
        .modifier(TextChangeModifier(text: text.text, animation: node.animation(), number: number))
    }

    private var points: CGFloat {
        guard let size = node.number("FontSize") ?? font?.size else {
            return font?.stylePoints ?? WholeWords.bodyPoints
        }
        return size * scale(of: size)
    }

    private func scale(of size: CGFloat) -> CGFloat {
        (size < 24 ? hundredPoints : hundredLargePoints) / 100
    }

    private var shownFont: Font? {
        if let name = theme.fontName(of: node) {
            let ownFont = Font.custom(name, fixedSize: points)
            return font?.hasEqualDigits == true ? ownFont.monospacedDigit() : ownFont
        }
        guard let size = node.number("FontSize") ?? font?.size else {
            return font?.font(size: nil)
        }
        return (font ?? .button).font(size: size * scale(of: size))
    }
}

// One of TextStyle.cs.
struct TextFont {
    static let button = TextFont(.body, weight: .medium)
    static let sectionPart = TextFont(.footnote)

    let style: Font.TextStyle
    // The style's own, for a text with a size of its own.
    let weight: Font.Weight
    let hasEqualDigits: Bool
    // For one that watchOS has no style for.
    let size: CGFloat?

    init(_ style: Font.TextStyle, weight: Font.Weight = .regular, hasEqualDigits: Bool = false, size: CGFloat? = nil) {
        self.style = style
        self.weight = weight
        self.hasEqualDigits = hasEqualDigits
        self.size = size
    }

    init(named name: String?) {
        switch name {
        case "Display":
            self.init(.largeTitle)
        case "LargeTitle":
            self.init(.title2)
        case "Title":
            self.init(.title3)
        case "Headline":
            self.init(.headline, weight: .semibold)
        case "Body", nil:
            self.init(.body)
        case "Caption":
            self.init(.caption)
        case "Footnote":
            self.init(.footnote)
        case "LargeNumeral":
            self.init(.largeTitle, hasEqualDigits: true, size: 50)
        case "Numeral":
            self.init(.largeTitle, hasEqualDigits: true)
        case "SmallNumeral":
            self.init(.title2, hasEqualDigits: true)
        case let name?:
            reportUnknownValue(name, of: "Style", on: "Label")
            self.init(.body)
        }
    }

    // At the text size that the user picked.
    var stylePoints: CGFloat {
        let styles: [Font.TextStyle: UIFont.TextStyle] = [
            .largeTitle: .largeTitle, .title2: .title2, .title3: .title3, .headline: .headline, .caption: .caption1, .footnote: .footnote,
        ]
        return UIFont.preferredFont(forTextStyle: styles[style] ?? .body).pointSize
    }

    func font(size: CGFloat?) -> Font {
        let font = size.map { Font.system(size: $0, weight: weight) } ?? Font.system(style)
        return hasEqualDigits ? font.monospacedDigit() : font
    }
}

extension UiNode {
    // The lines of a long text go where the control itself is.
    func textAlignment(isLeading: Bool) -> HorizontalAlignment {
        switch attribute("HorizontalTextAlignment") {
        case "Start":
            return .leading
        case "Center":
            return .center
        case "End":
            return .trailing
        case let alignment:
            if let alignment {
                reportUnknownValue(alignment, of: "HorizontalTextAlignment", on: type)
            }
            guard let options = layoutOption("HorizontalOptions") else {
                return isLeading ? .leading : .center
            }
            return Optional(options).horizontal
        }
    }

    // The modes that cut a text give it one line, unless it has a MaxLines.
    var maxLines: Int? {
        attribute("MaxLines").flatMap(Int.init) ?? ([nil, "WordWrap"].contains(attribute("LineBreakMode")) ? nil : 1)
    }

    var truncationMode: Text.TruncationMode {
        switch attribute("LineBreakMode") {
        case "HeadTruncation":
            return .head
        case "MiddleTruncation":
            return .middle
        case "TailTruncation", "WordWrap", nil:
            return .tail
        case let mode?:
            reportUnknownValue(mode, of: "LineBreakMode", on: type)
            return .tail
        }
    }

    // "Bold, Italic", as C# writes the values of a [Flags] enum.
    func flags(_ name: String, known: Set<String>) -> Set<String> {
        let flags = Set((attribute(name) ?? "").split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) })
        flags.subtracting(known).forEach { reportUnknownValue($0, of: name, on: type) }
        return flags
    }
}

extension View {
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
