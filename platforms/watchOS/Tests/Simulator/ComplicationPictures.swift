import SwiftUI
import WidgetKit

// The generated part of an app's extension has it (WatchOSComplicationFiles.cs).
let complicationAppGroup = ""

// Draws the complications of Kebechet.Watchious.Glance (src/Watchious.Glance/extension/watchOS) from what C# has written into
// tests/complications/entries.json: a column for each entry, a row for the types of a project, and in it each place that a watch face has.
// WidgetKit's own part is missing: what a corner shows along the edge of the screen, and the colors of the watch face.
@MainActor
enum ComplicationPictures {
    private static let name = "complications"

    private static let types: [ComplicationTypes] = [
        .shortText, [.shortText, .longText, .rangedValue], [.shortText, .longText, .goalProgress], .longText, .icon,
    ]

    static func compare(with pictures: Screenshots, from file: URL) -> [String] {
        pictures.removeResults(of: name)
        do {
            let data = try JSONDecoder().decode(ComplicationData.self, from: Data(contentsOf: file))
            let screens = data.entries.compactMap { entry in
                let renderer = ImageRenderer(content: Places(entry: entry, types: types))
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

    private struct Places: View {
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
            .padding(8)
            .background(.black)
            .environment(\.colorScheme, .dark)
            .environment(\.locale, Locale(identifier: "en_US"))
        }

        private func place(_ family: WidgetFamily, _ types: ComplicationTypes) -> some View {
            ComplicationPlace(id: "steps", types: types, entry: entry, family: family)
        }
    }
}
