import CoreLocation
import Foundation
import RelevanceKit

// When the watch may show the card in the Smart Stack by itself: GlanceDataRelevance of GlanceCardData.cs. Times are milliseconds since 1970.
struct GlanceRelevance: Decodable {
    let kind: String
    let start: Double?
    let end: Double?
    let priority: String?
    let latitude: Double?
    let longitude: Double?
    let meters: Double?

    var context: RelevantContext? {
        switch kind {
        case "time": time
        case "place": place
        case "home": .location(inferred: .home)
        case "work": .location(inferred: .work)
        case "school": .location(inferred: .school)
        case "commute": .location(inferred: .commute)
        case "wakeUp": .sleep(.wakeup)
        case "bedtime": .sleep(.bedtime)
        case "workout": .fitness(.workoutActive)
        case "headphones": .hardware(headphones: .connected)
        default: nil
        }
    }

    private var time: RelevantContext? {
        guard let start, let end, start <= end else {
            return nil
        }
        let kind: RelevantContext.DateKind = priority == "high" ? .scheduled : priority == "low" ? .informational : .default
        return .date(interval: DateInterval(start: Date(timeIntervalSince1970: start / 1000), end: Date(timeIntervalSince1970: end / 1000)), kind: kind)
    }

    private var place: RelevantContext? {
        guard let latitude, let longitude, let meters else {
            return nil
        }
        let center = CLLocationCoordinate2D(latitude: latitude, longitude: longitude)
        return .location(CLCircularRegion(center: center, radius: meters, identifier: "\(latitude),\(longitude)"))
    }
}
