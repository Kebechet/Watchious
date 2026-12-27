import SwiftUI
import WidgetKit

@MainActor
func makeCard(_ id: String) -> some WidgetConfiguration {
    makeGlanceWidget(kind: "cards", id: id, families: [.accessoryRectangular]) { entry in
        GlanceCardView(card: entry)
    }
}

// A card in the Smart Stack, or in the large place of a watch face: its title and its content, and beside them its buttons, each of which
// opens its own page. A tap beside the buttons opens the card's.
struct GlanceCardView: View {
    let card: GlanceCardEntry

    var body: some View {
        HStack(spacing: 6) {
            VStack(alignment: .leading, spacing: 2) {
                title
                content
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
            .accessibilityElement(children: .combine)
            .glanceDescription(card.description)
            if let buttons = card.buttons, !buttons.isEmpty {
                VStack(spacing: 4) {
                    ForEach(buttons.indices, id: \.self) { index in
                        CardButton(button: buttons[index])
                    }
                }
            }
        }
    }

    private var title: some View {
        HStack(spacing: 4) {
            // With a ring, the icon is in it.
            if card.progress == nil {
                GlanceIcon(element: card)
            }
            card.title.view
        }
        .font(.headline)
        .lineLimit(1)
        .minimumScaleFactor(0.7)
        .widgetAccentable()
    }

    @ViewBuilder
    private var content: some View {
        if let progress = card.progress {
            HStack(spacing: 6) {
                CardRing(card: card, progress: progress)
                VStack(alignment: .leading, spacing: 0) {
                    card.valueText?.view
                        .font(.title3)
                        .lineLimit(1)
                    card.body?.view
                        .font(.caption2)
                        .foregroundStyle(.secondary)
                        .lineLimit(card.valueText == nil ? 2 : 1)
                }
                .minimumScaleFactor(0.6)
            }
        } else if let rows = card.rows, !rows.isEmpty {
            // As many as there is room for with the user's size of text.
            ViewThatFits(in: .vertical) {
                ForEach((1...rows.count).reversed(), id: \.self) { count in
                    VStack(alignment: .leading, spacing: 0) {
                        ForEach(0..<count, id: \.self) { index in
                            CardRow(row: rows[index])
                        }
                    }
                }
            }
        } else if let body = card.body {
            body.view
                .font(.body)
                .lineLimit(2)
                .minimumScaleFactor(0.7)
        }
    }
}

private struct CardRing: View {
    let card: GlanceCardEntry
    let progress: Double

    var body: some View {
        ZStack {
            Circle()
                .stroke(.tertiary, lineWidth: 4)
            Circle()
                .trim(from: 0, to: progress)
                .stroke(style: StrokeStyle(lineWidth: 4, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .widgetAccentable()
            GlanceIcon(element: card)
                .font(.caption)
                .padding(8)
        }
        .padding(2)
        .frame(maxWidth: 40, maxHeight: 40)
        .aspectRatio(1, contentMode: .fit)
        .accessibilityHidden(true)
    }
}

private struct CardRow: View {
    let row: GlanceCardEntry.Row

    var body: some View {
        HStack(spacing: 4) {
            GlanceIcon(element: row)
                .frame(maxHeight: 14)
            row.text.view
            if let value = row.value {
                Spacer(minLength: 4)
                value.view
                    .foregroundStyle(.secondary)
                    .layoutPriority(1)
            }
        }
        .font(.footnote)
        .lineLimit(1)
    }
}

private struct CardButton: View {
    let button: GlanceCardEntry.Button

    var body: some View {
        if let url = makeGlanceURL(button.route) {
            Link(destination: url) {
                label
                    .frame(minWidth: 34, maxWidth: button.hasIcon ? 34 : 64, maxHeight: .infinity)
                    .background(.fill.secondary, in: .capsule)
            }
            // Without the shape that SwiftUI gives a link of its own, which is higher than half a card.
            .buttonStyle(.plain)
            .accessibilityLabel(button.text)
        }
    }

    @ViewBuilder
    private var label: some View {
        if button.hasIcon {
            GlanceIcon(element: button)
                .font(.body)
                .padding(4)
        } else {
            Text(verbatim: button.text)
                .font(.caption2)
                .lineLimit(1)
                .minimumScaleFactor(0.6)
                .padding(.horizontal, 6)
        }
    }
}
