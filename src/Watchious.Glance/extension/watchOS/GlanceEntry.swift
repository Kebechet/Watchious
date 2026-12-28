import Foundation
import SwiftUI

// What a complication or a card shows from a moment on. C# has written it (ComplicationData.cs, GlanceCardData.cs); times are milliseconds
// since 1970.
protocol GlanceEntry: Decodable {
    var start: Double? { get }
    var route: String? { get }

    // Before the app has run for the first time. A tap opens it.
    static func makeEmpty(title: String) -> Self
}

struct GlanceData<Entry: GlanceEntry>: Decodable {
    let entries: [Entry]
    let relevantWhen: [GlanceRelevance]?

    // Null before the app has run for the first time.
    static func read(kind: String, id: String) -> GlanceData? {
        findGlanceFile("\(kind).\(id)").flatMap { try? Data(contentsOf: $0) }.flatMap { try? JSONDecoder().decode(GlanceData.self, from: $0) }
    }
}

// The file that C# writes for a kind of WidgetKit, such as complications.steps (GlanceFiles.cs).
func findGlanceFile(_ kind: String) -> URL? {
    FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: glanceAppGroup)?
        .appending(path: "Library/Application Support/watchious/\(kind.replacingOccurrences(of: ".", with: "/")).json")
}

extension GlanceEntry {
    var startDate: Date? {
        start.map { Date(timeIntervalSince1970: $0 / 1000) }
    }

    var url: URL? {
        route.flatMap(makeGlanceURL)
    }
}

// The host opens the route of any scheme (HostExtensions.swift).
func makeGlanceURL(_ route: String) -> URL? {
    URL(string: "watchious://" + (route.hasPrefix("/") ? "" : "/") + route)
}

// With {0} in the place of the time that is left until the end, or has passed since the start.
struct GlanceText: Decodable {
    let text: String
    let end: Double?
    let start: Double?

    init(_ text: String) {
        self.text = text
        end = nil
        start = nil
    }

    // The watch counts by itself.
    var view: Text {
        let time: Text
        if let end {
            let date = Date(timeIntervalSince1970: end / 1000)
            time = Text(timerInterval: min(.now, date)...date, countsDown: true)
        } else if let start {
            time = Text(Date(timeIntervalSince1970: start / 1000), style: .timer)
        } else {
            return Text(verbatim: text)
        }
        let around = text.components(separatedBy: "{0}")
        return Text("\(Text(verbatim: around[0]))\(time)\(Text(verbatim: around[around.count - 1]))")
    }
}

// What may have an icon: GlanceElement.cs.
protocol GlanceElement {
    var icon: String? { get }
    var appleSymbol: String? { get }
    var image: String? { get }
}

extension GlanceElement {
    var hasIcon: Bool {
        image != nil || appleSymbol != nil || icon != nil
    }
}

struct GlanceIcon: View {
    let element: any GlanceElement

    var body: some View {
        if let picture {
            Image(uiImage: picture)
                .renderingMode(.template)
                .resizable()
                .scaledToFit()
                .frame(maxHeight: 24)
        } else if let symbol = findSymbol(named: element.appleSymbol, orOf: element.icon) {
            Image(systemName: symbol)
        }
    }

    // The app's images are in the app, which the extension is in: Counter.app/PlugIns/Glance.appex.
    private var picture: UIImage? {
        guard let image = element.image else {
            return nil
        }
        let app = Bundle.main.bundleURL.deletingLastPathComponent().deletingLastPathComponent()
        return Bundle(url: app).flatMap {
            // iOS looks for a name without an extension only among the .png files.
            UIImage(named: image, in: $0, with: nil) ?? UIImage(named: image + ".jpg", in: $0, with: nil)
        }
    }
}

extension View {
    // Without a text of the app's own, a screen reader says the texts that are shown.
    @ViewBuilder
    func glanceDescription(_ text: String?) -> some View {
        if let text {
            accessibilityLabel(text)
        } else {
            self
        }
    }
}
