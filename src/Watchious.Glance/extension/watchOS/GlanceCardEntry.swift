import Foundation

// What C# has written for a card: GlanceDataCard of GlanceCardData.cs.
struct GlanceCardEntry: GlanceEntry, GlanceElement {
    let start: Double?
    let title: GlanceText
    let body: GlanceText?
    let value: Double?
    let from: Double?
    let through: Double?
    let valueText: GlanceText?
    let icon: String?
    let appleSymbol: String?
    let image: String?
    let rows: [Row]?
    let buttons: [Button]?
    let description: String?
    let route: String?

    struct Row: Decodable, GlanceElement {
        let text: GlanceText
        let value: GlanceText?
        let icon: String?
        let appleSymbol: String?
        let image: String?
    }

    struct Button: Decodable, GlanceElement {
        let text: String
        let route: String
        let icon: String?
        let appleSymbol: String?
        let image: String?
    }

    // How much of the ring is full. Null without one.
    var progress: Double? {
        guard let value, let through, let from, from < through else {
            return nil
        }
        return min(max((value - from) / (through - from), 0), 1)
    }

    static func makeEmpty(title: String) -> GlanceCardEntry {
        GlanceCardEntry(
            start: nil, title: GlanceText(title), body: GlanceText("--"), value: nil, from: nil, through: nil, valueText: nil, icon: nil,
            appleSymbol: nil, image: nil, rows: nil, buttons: nil, description: nil, route: nil)
    }
}
