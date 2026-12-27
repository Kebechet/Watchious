import Foundation
import SwiftUI

// What C# has written for a complication: ComplicationData.cs. Times are milliseconds since 1970.
struct ComplicationData: Decodable {
    let entries: [ComplicationEntry]

    // Null before the app has run for the first time.
    static func read(_ id: String) -> ComplicationData? {
        guard let container = FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: complicationAppGroup) else {
            return nil
        }
        let file = container.appending(path: "Library/Application Support/watchious/complications/\(id).json")
        return (try? Data(contentsOf: file)).flatMap { try? JSONDecoder().decode(ComplicationData.self, from: $0) }
    }
}

struct ComplicationEntry: Decodable {
    let start: Double?
    let text: ComplicationText
    let title: ComplicationText?
    let longText: ComplicationText?
    let value: Double?
    let from: Double?
    let through: Double?
    let icon: String?
    let appleSymbol: String?
    let image: String?
    let description: String?
    let route: String?

    var startDate: Date? {
        start.map { Date(timeIntervalSince1970: $0 / 1000) }
    }

    // The scheme is the app's own way in: AppLinks.swift of the host opens the route of any.
    var url: URL? {
        route.flatMap { URL(string: "watchious://" + ($0.hasPrefix("/") ? "" : "/") + $0) }
    }
}

// With {0} in the place of the time that is left until the end, or has passed since the start.
struct ComplicationText: Decodable {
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
            time = Text(timerInterval: Date(timeIntervalSince1970: start / 1000)...Date.distantFuture, countsDown: false)
        } else {
            return Text(verbatim: text)
        }
        let around = text.components(separatedBy: "{0}")
        return Text("\(Text(verbatim: around[0]))\(time)\(Text(verbatim: around[around.count - 1]))")
    }
}
