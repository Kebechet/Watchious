import SwiftUI
import WatchKit

private let cardCornerRadius: CGFloat = 20

// A Card (Card.cs): a List's row, and outside a List a platter in the same color. With an OnClick it is a button.
struct CardNode: View {
    let node: UiNode
    let store: WatchiousStore
    let onClick: () -> Void
    @Environment(\.watchiousIsListRow) private var isListRow
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        if node.isCardButton, isListRow {
            Button(action: onClick) {
                rowContent
                    // SwiftUI dims only its own color, and what is in a List's row has one from the row (ListRows).
                    .opacity(isEnabled ? 1 : disabledOpacity)
            }
        } else if node.isCardButton {
            Button(action: onClick) {
                platter
            }
            .buttonStyle(.plain)
        } else if isListRow {
            rowContent
        } else {
            platter
        }
    }

    private var rowContent: some View {
        CardContent(node: node, store: store)
            .padding(.vertical, 6)
    }

    private var platter: some View {
        let shape = RoundedRectangle(cornerRadius: cardCornerRadius, style: .continuous)
        return CardContent(node: node, store: store)
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            .frame(minHeight: max(node.number("MinimumHeightRequest") ?? 0, 44), alignment: .top)
            .frame(maxHeight: node.number("HeightRequest") == nil ? nil : .infinity, alignment: .top)
            .background {
                CardBackground(node: node, shape: shape)
            }
            .contentShape(shape)
    }
}

private struct CardContent: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        let children = node.placedChildren
        VStack(alignment: .leading, spacing: 2) {
            if node.attribute("Time") == nil {
                title
            } else {
                // With a title that would break beside the time, the time is above it.
                ViewThatFits(in: .horizontal) {
                    HStack(alignment: .firstTextBaseline, spacing: 4) {
                        title
                        Spacer(minLength: 4)
                        time
                    }
                    VStack(alignment: .leading, spacing: 2) {
                        HStack(alignment: .firstTextBaseline, spacing: 4) {
                            icon
                            if node.symbolName != nil {
                                Spacer(minLength: 4)
                            }
                            time
                        }
                        titleText
                    }
                }
            }
            if let subtitle = node.attribute("Subtitle") {
                small(subtitle)
            }
            if !children.isEmpty {
                StackLayout(spacing: nil, fillsWidth: true) {
                    ForEach(children) { child in
                        NodeView(node: child, store: store)
                    }
                }
                .environment(\.watchiousLayoutParent, .card)
            }
        }
        .multilineTextAlignment(.leading)
        .frame(maxWidth: .infinity, alignment: .leading)
        .foregroundStyle(ifSet: textColor)
    }

    private var title: some View {
        HStack(alignment: .firstTextBaseline, spacing: 4) {
            icon
            titleText
        }
    }

    @ViewBuilder
    private var icon: some View {
        if let symbolName = node.symbolName {
            SymbolImage(name: symbolName)
                .font(.headline)
                .accessibilityHidden(true)
        }
    }

    @ViewBuilder
    private var titleText: some View {
        if let title = node.attribute("Title") {
            WholeWords(title)
                .font(.headline)
        }
    }

    @ViewBuilder
    private var time: some View {
        if let time = node.attribute("Time") {
            small(time)
                .lineLimit(1)
        }
    }

    // Gray is hard to read on a picture.
    private func small(_ text: String) -> some View {
        WholeWords(text)
            .font(.footnote)
            .foregroundStyle(node.attribute("BackgroundImageSource") == nil ? AnyShapeStyle(.secondary) : AnyShapeStyle(.primary))
    }

    // On a picture SwiftUI's own white.
    private var textColor: Color? {
        node.attribute("BackgroundImageSource") == nil ? node.textColor(in: theme) ?? theme.onSurface : .white
    }
}

// Behind a card, in its own shape or the one of a List's row.
struct CardBackground<S: InsettableShape>: View {
    let node: UiNode
    let shape: S
    @Environment(\.appTheme) private var theme

    var body: some View {
        let isOutlined = node.isOutlinedCard
        ZStack {
            if let style = BackgroundStyle(of: node, in: theme) {
                FillView(node: node, style: style, shape: shape)
            } else if !isOutlined {
                (theme.surface ?? AppTheme.plainSurface)
                    .clipShape(shape)
            }
            if !node.isPlaceholder, let source = node.attribute("BackgroundImageSource") {
                CardPicture(node: node, source: source)
                    .clipShape(shape)
            }
            if isOutlined {
                shape.strokeBorder(.white.opacity(0.35), lineWidth: 1)
            }
        }
    }
}

// As dark as Material's on Wear OS.
private struct CardPicture: View {
    let node: UiNode
    let source: String
    @Environment(\.displayScale) private var displayScale

    var body: some View {
        if PictureSource.isAddress(source) {
            let screen = WKInterfaceDevice.current().screenBounds.size
            PictureLoader(source: PictureSource(address: source, width: screen.width, height: nil, aspect: "AspectFill", screen: screen, displayScale: displayScale)) { picture in
                view(picture)
            }
        } else {
            view(node.appPicture("BackgroundImageSource"))
        }
    }

    private func view(_ picture: UIImage?) -> some View {
        Color.clear
            .overlay {
                if let picture {
                    Image(uiImage: picture)
                        .resizable()
                        .scaledToFill()
                }
            }
            .clipped()
            .overlay {
                if picture != nil {
                    Color.black.opacity(0.5)
                }
            }
    }
}

extension UiNode {
    var isCardButton: Bool {
        eventHandlerId("click") != nil
    }

    fileprivate var isOutlinedCard: Bool {
        switch attribute("Style") {
        case "Outlined":
            return true
        case "Filled", nil:
            return false
        case let style?:
            reportUnknownValue(style, of: "Style", on: type)
            return false
        }
    }
}
