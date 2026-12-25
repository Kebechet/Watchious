import SwiftUI

// The texts and rings that SwiftUI updates by itself, also on the always-on screen (Label.cs, ProgressView.cs): C# sends their dates
// once.
extension UiNode {
    var timerInterval: ClosedRange<Date>? {
        guard let start = date("TimerStart"), let end = date("TimerEnd") else {
            return nil
        }
        return start...end
    }

    var countsDown: Bool {
        attribute("CountsDown") != "false"
    }

    // What a Label shows.
    func shownText(isAmbient: Bool) -> Text {
        if let ambientText = attribute("AmbientText"), isAmbient {
            return Text(ambientText)
        }
        if let timerInterval {
            // Digits of one width, or the text would tremble.
            return Text(timerInterval: timerInterval, countsDown: countsDown).monospacedDigit()
        }
        guard let date = date("Date") else {
            return Text(joinedText)
        }
        switch attribute("DateStyle") {
        case "Date":
            return Text(date, style: .date)
        case "Relative":
            return Text(date, style: .relative).monospacedDigit()
        case "Offset":
            return Text(date, style: .offset).monospacedDigit()
        case "Timer":
            return Text(date, style: .timer).monospacedDigit()
        case let style:
            if let style, style != "Time" {
                reportUnknownValue(style, of: "DateStyle", on: type)
            }
            return Text(date, style: .time)
        }
    }

    private func date(_ name: String) -> Date? {
        attribute(name).flatMap(Double.init).map { Date(timeIntervalSince1970: $0 / 1000) }
    }
}
