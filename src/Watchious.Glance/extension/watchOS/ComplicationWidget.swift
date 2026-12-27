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

@MainActor
func makeComplication(_ id: String, types: ComplicationTypes) -> some WidgetConfiguration {
    makeGlanceWidget(kind: "complications", id: id, families: types.families) { entry in
        ComplicationView(id: id, types: types, entry: entry)
    }
}
