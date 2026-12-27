import SwiftUI

// A DatePicker or TimePicker (DatePicker.cs, TimePicker.cs): SwiftUI's row, which opens a screen of its own.
struct DateOrTimePickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.appTheme) private var theme

    var body: some View {
        let title = node.attribute("Text") ?? ""
        Group {
            if isDate {
                DatePicker(title, selection: selection, in: dates, displayedComponents: .date)
            } else {
                DatePicker(title, selection: selection, displayedComponents: node.attribute("ShowsSeconds") == "true" ? .hourMinuteAndSecond : .hourAndMinute)
            }
        }
        .foregroundStyle(ifSet: node.textColor(in: theme))
    }

    private var isDate: Bool {
        node.type == "DatePicker"
    }

    private var dates: ClosedRange<Date> {
        let earliest = day(node.attribute("MinimumDate"), hour: 0)
        return earliest...max(earliest, day(node.attribute("MaximumDate"), hour: 23))
    }

    private var selection: Binding<Date> {
        Binding(
            get: { isDate ? day(node.attribute("Date"), hour: 12) : time(node.attribute("Time")) },
            set: { date in
                let parts = calendar.dateComponents([.year, .month, .day, .hour, .minute, .second], from: date)
                let value = isDate
                    ? String(format: "%04d-%02d-%02d", parts.year ?? 0, parts.month ?? 0, parts.day ?? 0)
                    : String(format: "%02d:%02d:%02d", parts.hour ?? 0, parts.minute ?? 0, parts.second ?? 0)
                if value != node.attribute(isDate ? "Date" : "Time"), let eventHandlerId = node.eventHandlerId("selected") {
                    store.dispatch(eventHandlerId, "selected", value: value)
                }
            }
        )
    }

    // C#'s, whatever the watch's own calendar is.
    private var calendar: Calendar {
        Calendar(identifier: .gregorian)
    }

    private func day(_ text: String?, hour: Int) -> Date {
        let parts = numbers(in: text)
        return calendar.date(from: DateComponents(year: parts[0], month: parts[1], day: parts[2], hour: hour)) ?? .now
    }

    // Of a day on which no clock changes.
    private func time(_ text: String?) -> Date {
        let parts = numbers(in: text)
        return calendar.date(from: DateComponents(year: 2001, month: 1, day: 1, hour: parts[0], minute: parts[1], second: parts[2])) ?? .now
    }

    private func numbers(in text: String?) -> [Int] {
        let numbers = (text ?? "").split { "-:".contains($0) }.compactMap { Int($0) }
        return numbers.count == 3 ? numbers : [0, 0, 0]
    }
}

// A DurationPicker (DurationPicker.cs), which SwiftUI doesn't have: a button that opens a screen with a wheel for each unit.
struct DurationPickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @State private var isOpen = false
    @Environment(\.locale) private var locale
    @Environment(\.layoutDirection) private var layoutDirection

    var body: some View {
        let units = self.units
        // Without the zeros: "1 hr, 30 min".
        let format = Duration.UnitsFormatStyle(allowedUnits: Set(units.map(\.unit)), width: .abbreviated).locale(locale)
        ButtonNode(node: node, onClick: { isOpen = true }, chosen: Duration.seconds(duration - duration % (units.last?.seconds ?? 1)).formatted(format))
            .sheet(isPresented: $isOpen) {
                DurationWheels(title: node.attribute("Text") ?? "", units: units, duration: duration) { duration in
                    isOpen = false
                    if duration != self.duration, let eventHandlerId = node.eventHandlerId("selected") {
                        store.dispatch(eventHandlerId, "selected", value: String(duration))
                    }
                }
                // A sheet starts again with watchOS' own.
                .environment(\.layoutDirection, layoutDirection)
            }
    }

    private var duration: Int {
        node.attribute("Duration").flatMap { Int($0) } ?? 0
    }

    private var units: [DurationUnit] {
        switch node.attribute("Units") {
        case "HoursMinutesSeconds":
            return [.hours, .minutes, .seconds]
        case "HoursMinutes":
            return [.hours, .minutes]
        case "MinutesSeconds":
            return [.minutes, .seconds]
        case let units:
            reportUnknownValue(units ?? "", of: "Units", on: node.type)
            return [.hours, .minutes, .seconds]
        }
    }
}

private struct DurationUnit {
    static let hours = DurationUnit(unit: .hours, name: .hours, seconds: 3600, count: 24)
    static let minutes = DurationUnit(unit: .minutes, name: .minutes, seconds: 60, count: 60)
    static let seconds = DurationUnit(unit: .seconds, name: .seconds, seconds: 1, count: 60)

    let unit: Duration.UnitsFormatStyle.Unit
    let name: UnitDuration
    let seconds: Int
    let count: Int
}

private struct DurationWheels: View {
    let title: String
    let units: [DurationUnit]
    let onChoose: (Int) -> Void
    @State private var amounts: [Int]
    @Environment(\.locale) private var locale

    init(title: String, units: [DurationUnit], duration: Int, onChoose: @escaping (Int) -> Void) {
        self.title = title
        self.units = units
        self.onChoose = onChoose
        _amounts = State(initialValue: units.map { duration / $0.seconds % $0.count })
    }

    var body: some View {
        NavigationStack {
            HStack(spacing: 2) {
                ForEach(units.indices, id: \.self) { index in
                    let name = name(of: units[index])
                    VStack(spacing: 2) {
                        Text(name)
                            .font(.footnote)
                            .lineLimit(1)
                            .minimumScaleFactor(0.5)
                            // The wheel says it.
                            .accessibilityHidden(true)
                        Picker(name, selection: $amounts[index]) {
                            ForEach(0..<units[index].count, id: \.self) { amount in
                                Text(amount, format: .number)
                            }
                        }
                        .pickerStyle(.wheel)
                        .labelsHidden()
                    }
                }
            }
            .navigationTitle(title)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("OK", systemImage: "checkmark") {
                        onChoose(zip(units, amounts).map { $0.seconds * $1 }.reduce(0, +))
                    }
                }
            }
        }
    }

    // "min", in the app's language.
    private func name(of unit: DurationUnit) -> String {
        let formatter = MeasurementFormatter()
        formatter.locale = locale
        formatter.unitStyle = .short
        return formatter.string(from: unit.name)
    }
}
