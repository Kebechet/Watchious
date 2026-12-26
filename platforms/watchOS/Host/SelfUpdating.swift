import SwiftUI

// A timer whose digits roll, which those of SwiftUI's own timer text don't do.
struct RollingTimer<Content: View>: View {
    let interval: ClosedRange<Date>
    let countsDown: Bool
    @ViewBuilder let content: (Text, Double) -> Content

    var body: some View {
        let duration = interval.upperBound.timeIntervalSince(interval.lowerBound)
        // It ends on a full second.
        let firstSecond = countsDown ? interval.upperBound.addingTimeInterval(-duration.rounded(.up)) : interval.lowerBound
        TimelineView(.periodic(from: firstSecond, by: 1)) { context in
            let now = min(max(context.date, interval.lowerBound), interval.upperBound)
            // On a tick the date can be a hair before the full second.
            let seconds = countsDown
                ? max(0, (interval.upperBound.timeIntervalSince(now) - 0.01).rounded(.up))
                : (now.timeIntervalSince(interval.lowerBound) + 0.01).rounded(.down)
            let text = Duration.seconds(seconds).formatted(.time(pattern: seconds < 3600 ? .minuteSecond : .hourMinuteSecond))
            content(Text(text).monospacedDigit(), seconds)
                .accessibilityLabel(Text(timerInterval: interval, countsDown: countsDown))
        }
    }
}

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
    func shownText(isAmbient: Bool) -> MeasuredText {
        if let ambientText = attribute("AmbientText"), isAmbient {
            return MeasuredText(ambientText)
        }
        if let timerInterval {
            // Digits of one width, or the text would tremble.
            return MeasuredText(onOneLine: Text(timerInterval: timerInterval, countsDown: countsDown).monospacedDigit())
        }
        guard let date = date("Date") else {
            return MeasuredText(joinedText)
        }
        // SwiftUI doesn't tell the words of a duration.
        let unknown: [String] = []
        switch attribute("DateStyle") {
        case "Date":
            return MeasuredText(text: Text(date, style: .date), words: widestWords(in: date.formatted(date: .long, time: .omitted)))
        case "Relative":
            return MeasuredText(text: Text(date, style: .relative).monospacedDigit(), words: unknown)
        case "Offset":
            return MeasuredText(text: Text(date, style: .offset).monospacedDigit(), words: unknown)
        case "Timer":
            return MeasuredText(onOneLine: Text(date, style: .timer).monospacedDigit())
        case let style:
            if let style, style != "Time" {
                reportUnknownValue(style, of: "DateStyle", on: type)
            }
            return MeasuredText(onOneLine: Text(date, style: .time))
        }
    }

    private func date(_ name: String) -> Date? {
        attribute(name).flatMap(Double.init).map { Date(timeIntervalSince1970: $0 / 1000) }
    }
}
