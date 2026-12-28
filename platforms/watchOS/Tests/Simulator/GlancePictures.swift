import SwiftUI
import WidgetKit

// The generated part of an app's extension has it (WatchOSGlanceFiles.cs).
let glanceAppGroup = ""

// Draws the complications and the cards of Kebechet.Watchious.Glance (src/Watchious.Glance/extension/watchOS) from what C# has written into
// tests/glance. WidgetKit's own part is missing: what a corner shows along the edge of the screen, and the colors of the watch face.
@MainActor
enum GlancePictures {
    private static let complicationTypes: [ComplicationTypes] = [
        .shortText, [.shortText, .longText, .rangedValue], [.shortText, .longText, .goalProgress], .longText, .icon,
    ]

    static func compare(with pictures: Screenshots, from folder: URL) -> [String] {
        compare("complications", with: pictures, from: folder.appending(path: "complications.json")) { (entry: ComplicationEntry) in
            Complications(entry: entry, types: complicationTypes)
        }
        + compare("glance-cards", with: pictures, from: folder.appending(path: "cards.json")) { (card: GlanceCardEntry) in
            Cards(card: card)
        }
        + findUnknownRelevances(in: folder.appending(path: "cards.json"))
    }

    // The file has one of each.
    private static func findUnknownRelevances(in file: URL) -> [String] {
        do {
            let relevances = try JSONDecoder().decode(GlanceData<GlanceCardEntry>.self, from: Data(contentsOf: file)).relevantWhen ?? []
            let unknown = relevances.filter { $0.context == nil }.map { "glance-cards: the watch knows no relevance \($0.kind)" }
            return relevances.isEmpty ? ["glance-cards: no card is relevant"] : unknown
        } catch {
            return ["glance-cards: \(error)"]
        }
    }

    private static func compare<Entry: GlanceEntry>(
        _ name: String, with pictures: Screenshots, from file: URL, draw: (Entry) -> some View
    ) -> [String] {
        pictures.removeResults(of: name)
        do {
            let data = try JSONDecoder().decode(GlanceData<Entry>.self, from: Data(contentsOf: file))
            let screens = data.entries.compactMap { entry in
                let content = draw(entry)
                    .padding(8)
                    .background(.black)
                    .environment(\.colorScheme, .dark)
                    .environment(\.locale, Locale(identifier: "en_US"))
                let renderer = ImageRenderer(content: content)
                renderer.scale = 2
                renderer.isOpaque = true
                return renderer.uiImage
            }
            if screens.isEmpty {
                return ["\(name): nothing is drawn"]
            }
            return pictures.compare(name, screens, layouts: "", isSecondTry: false).map { [$0] } ?? []
        } catch {
            return ["\(name): \(error)"]
        }
    }

    // A column for each entry, a row for the types of a project, and in it each place that a watch face has.
    private struct Complications: View {
        let entry: ComplicationEntry
        let types: [ComplicationTypes]

        var body: some View {
            VStack(alignment: .leading, spacing: 8) {
                ForEach(types, id: \.rawValue) { types in
                    HStack(spacing: 8) {
                        place(.accessoryCircular, types).frame(width: 42, height: 42)
                        place(.accessoryCorner, types).frame(width: 30, height: 30)
                        VStack(spacing: 4) {
                            place(.accessoryRectangular, types).frame(width: 150, height: 56)
                            place(.accessoryInline, types).frame(width: 150, height: 16)
                        }
                    }
                }
            }
        }

        private func place(_ family: WidgetFamily, _ types: ComplicationTypes) -> some View {
            ComplicationPlace(id: "steps", types: types, entry: entry, family: family)
        }
    }

    // In the Smart Stack of a 40 mm and of a 49 mm watch. The sizes are from Apple's Human Interface Guidelines:
    // https://developer.apple.com/design/human-interface-guidelines/widgets
    private struct Cards: View {
        let card: GlanceCardEntry

        var body: some View {
            VStack(alignment: .leading, spacing: 8) {
                place(width: 152, height: 69.5)
                place(width: 198, height: 81.5)
            }
        }

        private func place(width: CGFloat, height: CGFloat) -> some View {
            GlanceCardView(card: card)
                .padding(8)
                .frame(width: width, height: height)
                .background(.fill.tertiary, in: .rect(cornerRadius: 20))
        }
    }
}
