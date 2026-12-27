import SwiftUI
import WidgetKit

// An entry in the place that the watch face or the Smart Stack gives it.
struct ComplicationView: View {
    let id: String
    let types: ComplicationTypes
    let entry: ComplicationEntry
    @Environment(\.widgetFamily) private var family

    var body: some View {
        ComplicationPlace(id: id, types: types, entry: entry, family: family)
    }
}

// A view of its own, as only WidgetKit can set the family: Tests/Simulator/ComplicationPictures.swift draws it in all of them.
struct ComplicationPlace: View {
    let id: String
    let types: ComplicationTypes
    let entry: ComplicationEntry
    let family: WidgetFamily

    var body: some View {
        place
            .accessibilityElement(children: .combine)
            .glanceDescription(entry.description)
    }

    @ViewBuilder
    private var place: some View {
        switch family {
        case .accessoryInline:
            Label {
                (types.contains(.longText) ? entry.longText ?? entry.text : entry.text).view
            } icon: {
                GlanceIcon(element: entry)
            }
        case .accessoryRectangular:
            card
        case .accessoryCorner:
            corner
        default:
            circle
        }
    }

    private var card: some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack(spacing: 4) {
                GlanceIcon(element: entry)
                title
            }
            .font(.headline)
            .widgetAccentable()
            (entry.longText ?? entry.text).view
            if let gauge {
                Gauge(value: gauge.value, in: gauge.range) {
                    EmptyView()
                }
                .gaugeStyle(.accessoryLinearCapacity)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    @ViewBuilder
    private var corner: some View {
        if let gauge {
            mark
                .widgetLabel {
                    Gauge(value: gauge.value, in: gauge.range) {
                        entry.text.view
                    } currentValueLabel: {
                        entry.text.view
                    }
                }
        } else if entry.hasIcon, types.contains(.shortText) {
            mark
                .widgetLabel { entry.text.view }
        } else {
            mark
        }
    }

    // The icon, or without one the text.
    @ViewBuilder
    private var mark: some View {
        if entry.hasIcon {
            GlanceIcon(element: entry)
                .font(.title2)
                .widgetAccentable()
        } else {
            entry.text.view
                .font(.title3)
                .minimumScaleFactor(0.4)
        }
    }

    @ViewBuilder
    private var circle: some View {
        if let gauge {
            if types.contains(.goalProgress) {
                Gauge(value: gauge.value, in: gauge.range) {
                    EmptyView()
                } currentValueLabel: {
                    lines
                }
                .gaugeStyle(.accessoryCircularCapacity)
            } else {
                Gauge(value: gauge.value, in: gauge.range) {
                    GlanceIcon(element: entry)
                } currentValueLabel: {
                    entry.text.view
                }
                .gaugeStyle(.accessoryCircular)
            }
        } else {
            ZStack {
                AccessoryWidgetBackground()
                if types.contains(.shortText) {
                    lines
                        .padding(4)
                } else {
                    mark
                }
            }
        }
    }

    private var lines: some View {
        VStack(spacing: 0) {
            if entry.hasIcon {
                GlanceIcon(element: entry)
                    .font(.caption2)
                    .widgetAccentable()
            } else if let title = entry.title {
                title.view
                    .font(.caption2)
            }
            entry.text.view
                .font(.headline)
        }
        .multilineTextAlignment(.center)
        .lineLimit(1)
        .minimumScaleFactor(0.4)
    }

    private var title: Text {
        entry.title?.view ?? Text(LocalizedStringKey("complications." + id + ".title"))
    }

    private var gauge: (value: Double, range: ClosedRange<Double>)? {
        guard let value = entry.value, let through = entry.through, !types.isDisjoint(with: [.rangedValue, .goalProgress]) else {
            return nil
        }
        let from = types.contains(.goalProgress) ? 0 : entry.from ?? 0
        return from < through ? (min(max(value, from), through), from...through) : nil
    }
}
