import Foundation

// What C# has written for a complication: ComplicationDataEntry of ComplicationData.cs.
struct ComplicationEntry: GlanceEntry, GlanceElement {
    let start: Double?
    let text: GlanceText
    let title: GlanceText?
    let longText: GlanceText?
    let value: Double?
    let from: Double?
    let through: Double?
    let icon: String?
    let appleSymbol: String?
    let image: String?
    let description: String?
    let route: String?

    static func makeEmpty(title: String) -> ComplicationEntry {
        ComplicationEntry(
            start: nil, text: GlanceText("--"), title: GlanceText(title), longText: nil, value: nil, from: nil, through: nil, icon: nil,
            appleSymbol: nil, image: nil, description: nil, route: nil)
    }
}
