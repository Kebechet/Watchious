import SwiftUI
import WidgetKit

// The types in the project's <WatchiousComplication Types="..." />.
struct ComplicationTypes: OptionSet {
    let rawValue: Int

    static let shortText = ComplicationTypes(rawValue: 1)
    static let longText = ComplicationTypes(rawValue: 2)
    static let rangedValue = ComplicationTypes(rawValue: 4)
    static let goalProgress = ComplicationTypes(rawValue: 8)
    static let icon = ComplicationTypes(rawValue: 16)

    var families: [WidgetFamily] {
        var families: [WidgetFamily] = []
        if !isDisjoint(with: [.shortText, .rangedValue, .goalProgress, .icon]) {
            families += [.accessoryCircular, .accessoryCorner]
        }
        if contains(.longText) {
            families.append(.accessoryRectangular)
        }
        if !isDisjoint(with: [.shortText, .longText]) {
            families.append(.accessoryInline)
        }
        return families
    }
}

// The build writes a Widget for each complication of the app, which is one of these (WatchOSComplicationFiles.cs in Watchious.Doctor).
// The texts are in its Localizable.strings.
@MainActor
func makeComplication(_ id: String, types: ComplicationTypes) -> some WidgetConfiguration {
    StaticConfiguration(kind: id, provider: ComplicationProvider(id: id)) { shown in
        ComplicationView(id: id, types: types, entry: shown.entry)
            .containerBackground(.fill.tertiary, for: .widget)
            .widgetURL(shown.entry?.url)
    }
    .configurationDisplayName(LocalizedStringKey("\(id)_title"))
    .description(LocalizedStringKey("\(id)_description"))
    .supportedFamilies(types.families)
}

struct ShownEntry: TimelineEntry {
    let date: Date
    // Null for a complication that has nothing to show.
    let entry: ComplicationEntry?
}

struct ComplicationProvider: TimelineProvider {
    let id: String

    func placeholder(in context: Context) -> ShownEntry {
        preview
    }

    // The list of complications shows what the project says, not what the user has.
    func getSnapshot(in context: Context, completion: @escaping (ShownEntry) -> Void) {
        completion(context.isPreview ? preview : timeline[0])
    }

    // The app asks for a new one whenever it has written something.
    func getTimeline(in context: Context, completion: @escaping (Timeline<ShownEntry>) -> Void) {
        completion(Timeline(entries: timeline, policy: .never))
    }

    private var timeline: [ShownEntry] {
        guard let data = ComplicationData.read(id) else {
            return [ShownEntry(date: .now, entry: .empty)]
        }
        // Always one for now, or WidgetKit shows a placeholder until the first one starts.
        let now = Date.now
        let current = data.entries.lastIndex { ($0.startDate ?? now) <= now }
        let later = data.entries.suffix(from: current.map { $0 + 1 } ?? 0)
        return [ShownEntry(date: now, entry: current.map { data.entries[$0] })] + later.map { ShownEntry(date: $0.startDate ?? now, entry: $0) }
    }

    private var preview: ShownEntry {
        let text = NSLocalizedString("\(id)_preview", comment: "")
        let data = try? JSONDecoder().decode(ComplicationData.self, from: Data(text.utf8))
        return ShownEntry(date: .now, entry: data?.entries.first)
    }
}

extension ComplicationEntry {
    // Before the app has run for the first time. A tap opens it.
    static let empty = ComplicationEntry(
        start: nil, text: ComplicationText("--"), title: nil, longText: nil, value: nil, from: nil, through: nil, icon: nil,
        appleSymbol: nil, image: nil, description: nil, route: nil)
}
