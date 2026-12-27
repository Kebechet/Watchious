import SwiftUI
import WidgetKit

// An entry in the place that the watch face or the Smart Stack gives it.
struct ComplicationView: View {
    let id: String
    let types: ComplicationTypes
    let entry: ComplicationEntry?
    @Environment(\.widgetFamily) private var family

    var body: some View {
        if let entry {
            ComplicationPlace(id: id, types: types, entry: entry, family: family)
        }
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
            .description(entry.description)
    }

    @ViewBuilder
    private var place: some View {
        switch family {
        case .accessoryInline:
            Label {
                (types.contains(.longText) ? entry.longText ?? entry.text : entry.text).view
            } icon: {
                ComplicationIcon(entry: entry)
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
                ComplicationIcon(entry: entry)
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
            ComplicationIcon(entry: entry)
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
                    ComplicationIcon(entry: entry)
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
                ComplicationIcon(entry: entry)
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
        entry.title?.view ?? Text(LocalizedStringKey(id + "_title"))
    }

    private var gauge: (value: Double, range: ClosedRange<Double>)? {
        guard let value = entry.value, let through = entry.through, !types.isDisjoint(with: [.rangedValue, .goalProgress]) else {
            return nil
        }
        let from = types.contains(.goalProgress) ? 0 : entry.from ?? 0
        return from < through ? (min(max(value, from), through), from...through) : nil
    }
}

extension ComplicationEntry {
    var hasIcon: Bool {
        image != nil || appleSymbol != nil || icon != nil
    }
}

private struct ComplicationIcon: View {
    let entry: ComplicationEntry

    var body: some View {
        if let picture {
            Image(uiImage: picture)
                .renderingMode(.template)
                .resizable()
                .scaledToFit()
                .frame(maxHeight: 24)
        } else if let symbol = findSymbol(named: entry.appleSymbol, orOf: entry.icon) {
            Image(systemName: symbol)
        }
    }

    // The app's images are in the app, which the extension is in: Counter.app/PlugIns/Complications.appex.
    private var picture: UIImage? {
        guard let image = entry.image else {
            return nil
        }
        let app = Bundle.main.bundleURL.deletingLastPathComponent().deletingLastPathComponent()
        return Bundle(url: app).flatMap {
            // iOS looks for a name without an extension only among the .png files.
            UIImage(named: image, in: $0, with: nil) ?? UIImage(named: image + ".jpg", in: $0, with: nil)
        }
    }
}

private extension View {
    @ViewBuilder
    func description(_ text: String?) -> some View {
        if let text {
            accessibilityLabel(text)
        } else {
            self
        }
    }
}
