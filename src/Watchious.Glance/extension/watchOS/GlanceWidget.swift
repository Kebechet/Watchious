import SwiftUI
import WidgetKit

// The build writes a Widget for each complication and each card of the app, which is one of these (WatchOSGlanceFiles.cs in
// Watchious.Doctor). The texts are in its Localizable.strings. The kind is complications or cards.
@MainActor
func makeGlanceWidget<Entry: GlanceEntry>(
    kind: String, id: String, families: [WidgetFamily], @ViewBuilder content: @escaping (Entry) -> some View
) -> some WidgetConfiguration {
    let name = "\(kind).\(id)"
    return StaticConfiguration(kind: name, provider: GlanceProvider<Entry>(kind: kind, id: id)) { shown in
        // Nil for one that has nothing to show.
        Group {
            if let entry = shown.entry {
                content(entry)
            }
        }
        .containerBackground(.fill.tertiary, for: .widget)
        .widgetURL(shown.entry?.url)
    }
    // Not LocalizedStringKey("\(name).title"), a text with a place for the name: with one the extension crashes when the watch asks it for its
    // widgets ("Formatted text for `configurationDisplayName` is not supported"), and the watch lists none of them.
    .configurationDisplayName(LocalizedStringKey(name + ".title"))
    .description(LocalizedStringKey(name + ".description"))
    .supportedFamilies(families)
}

struct ShownEntry<Entry: GlanceEntry>: TimelineEntry {
    let date: Date
    let entry: Entry?
}

struct GlanceProvider<Entry: GlanceEntry>: TimelineProvider {
    let kind: String
    let id: String

    func placeholder(in context: Context) -> ShownEntry<Entry> {
        preview
    }

    // The watch's list shows what the project says, not what the user has.
    func getSnapshot(in context: Context, completion: @escaping (ShownEntry<Entry>) -> Void) {
        completion(context.isPreview ? preview : timeline[0])
    }

    // The app asks for a new one whenever it has written something.
    func getTimeline(in context: Context, completion: @escaping (Timeline<ShownEntry<Entry>>) -> Void) {
        completion(Timeline(entries: timeline, policy: .never))
    }

    func relevance() async -> WidgetRelevance<Void> {
        let contexts = GlanceData<Entry>.read(kind: kind, id: id)?.relevantWhen?.compactMap(\.context) ?? []
        return WidgetRelevance(contexts.map { WidgetRelevanceAttribute(context: $0) })
    }

    private var timeline: [ShownEntry<Entry>] {
        guard let data = GlanceData<Entry>.read(kind: kind, id: id) else {
            return [ShownEntry(date: .now, entry: .makeEmpty(title: findText("title")))]
        }
        // Always one for now, or WidgetKit shows a placeholder until the first one starts.
        let now = Date.now
        let current = data.entries.lastIndex { ($0.startDate ?? now) <= now }
        let later = data.entries.suffix(from: current.map { $0 + 1 } ?? 0)
        return [ShownEntry(date: now, entry: current.map { data.entries[$0] })] + later.map { ShownEntry(date: $0.startDate ?? now, entry: $0) }
    }

    private var preview: ShownEntry<Entry> {
        let data = try? JSONDecoder().decode(GlanceData<Entry>.self, from: Data(findText("preview").utf8))
        return ShownEntry(date: .now, entry: data?.entries.first)
    }

    private func findText(_ name: String) -> String {
        NSLocalizedString("\(kind).\(id).\(name)", comment: "")
    }
}
