import SwiftUI

// A DatePicker, TimePicker or DurationPicker (DatePicker.cs and the others): a button that opens a screen with wheels for the value.
private struct ScreenPicker<Value, Wheels: View>: View {
    let node: UiNode
    let store: WatchiousStore
    let value: Value
    // As the user reads it, and as C# does.
    let chosen: String
    let sent: (Value) -> String
    @ViewBuilder let wheels: (Binding<Value>) -> Wheels
    @State private var isOpen = false
    @Environment(\.layoutDirection) private var layoutDirection

    var body: some View {
        ButtonNode(node: node, onClick: { isOpen = true }, chosen: chosen)
            .sheet(isPresented: $isOpen) {
                WheelsScreen(title: node.attribute("Text") ?? "", value: value, wheels: wheels) { newValue in
                    isOpen = false
                    if sent(newValue) != sent(value), let eventHandlerId = node.eventHandlerId("selected") {
                        store.dispatch(eventHandlerId, "selected", value: sent(newValue))
                    }
                }
                // A sheet starts again with watchOS' own.
                .environment(\.layoutDirection, layoutDirection)
            }
    }
}

// It keeps the value until the user confirms it.
private struct WheelsScreen<Value, Wheels: View>: View {
    let title: String
    let wheels: (Binding<Value>) -> Wheels
    let onConfirm: (Value) -> Void
    @State private var value: Value

    init(title: String, value: Value, wheels: @escaping (Binding<Value>) -> Wheels, onConfirm: @escaping (Value) -> Void) {
        self.title = title
        self.wheels = wheels
        self.onConfirm = onConfirm
        _value = State(initialValue: value)
    }

    var body: some View {
        NavigationStack {
            wheels($value)
                .navigationTitle(title)
                .toolbar {
                    ToolbarItem(placement: .confirmationAction) {
                        Button(role: .confirm) {
                            onConfirm(value)
                        }
                    }
                }
        }
    }
}

// SwiftUI's DatePicker draws its wheels where it is: in a row they have too little room, and there is none for its title.
struct DateOrTimePickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.locale) private var locale

    var body: some View {
        ScreenPicker(node: node, store: store, value: date, chosen: date.formatted(format), sent: sent) { date in
            Group {
                if isDate {
                    DatePicker("", selection: date, in: dates, displayedComponents: .date)
                } else {
                    DatePicker("", selection: date, displayedComponents: showsSeconds ? .hourMinuteAndSecond : .hourAndMinute)
                }
            }
            .labelsHidden()
            .modifier(TryStyle(isWheel: (node.attribute("Text") ?? "").hasSuffix("wheel")))
        }
    }

    private var isDate: Bool {
        node.type == "DatePicker"
    }

    private var showsSeconds: Bool {
        node.attribute("ShowsSeconds") == "true"
    }

    private var format: Date.FormatStyle {
        isDate
            ? Date.FormatStyle(date: .abbreviated, time: .omitted, locale: locale)
            : Date.FormatStyle(date: .omitted, time: showsSeconds ? .standard : .shortened, locale: locale)
    }

    private var date: Date {
        isDate ? day(node.attribute("Date"), hour: 12) : time(node.attribute("Time"))
    }

    private var dates: ClosedRange<Date> {
        let earliest = day(node.attribute("MinimumDate"), hour: 0)
        return earliest...max(earliest, day(node.attribute("MaximumDate"), hour: 23))
    }

    private func sent(_ date: Date) -> String {
        let parts = calendar.dateComponents([.year, .month, .day, .hour, .minute, .second], from: date)
        return isDate
            ? String(format: "%04d-%02d-%02d", parts.year ?? 0, parts.month ?? 0, parts.day ?? 0)
            : String(format: "%02d:%02d:%02d", parts.hour ?? 0, parts.minute ?? 0, parts.second ?? 0)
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

struct TryStyle: ViewModifier {
    let isWheel: Bool

    @ViewBuilder
    func body(content: Content) -> some View {
        if isWheel {
            content.datePickerStyle(.wheel)
        } else {
            content
        }
    }
}

// SwiftUI has none.
struct DurationPickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.locale) private var locale

    var body: some View {
        let units = self.units
        // Without the zeros: "1 hr, 30 min".
        let format = Duration.UnitsFormatStyle(allowedUnits: Set(units.map(\.unit)), width: .abbreviated).locale(locale)
        let duration = node.attribute("Duration").flatMap { Int($0) } ?? 0
        let shown = duration - duration % (units.last?.seconds ?? 1)
        ScreenPicker(node: node, store: store, value: shown, chosen: Duration.seconds(shown).formatted(format), sent: { String($0) }) { duration in
            HStack(spacing: 2) {
                ForEach(units.indices, id: \.self) { index in
                    DurationWheel(unit: units[index], duration: duration)
                }
            }
        }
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

private struct DurationWheel: View {
    let unit: DurationUnit
    @Binding var duration: Int
    @Environment(\.locale) private var locale

    var body: some View {
        VStack(spacing: 2) {
            Text(name)
                .font(.footnote)
                .lineLimit(1)
                .minimumScaleFactor(0.5)
                // The wheel says it.
                .accessibilityHidden(true)
            Picker(name, selection: amount) {
                ForEach(0..<unit.count, id: \.self) { amount in
                    Text(amount, format: .number)
                }
            }
            .pickerStyle(.wheel)
            .labelsHidden()
        }
    }

    private var amount: Binding<Int> {
        Binding(
            get: { duration / unit.seconds % unit.count },
            set: { newAmount in duration += (newAmount - duration / unit.seconds % unit.count) * unit.seconds }
        )
    }

    // "min", in the app's language.
    private var name: String {
        let formatter = MeasurementFormatter()
        formatter.locale = locale
        formatter.unitStyle = .short
        return formatter.string(from: unit.name)
    }
}
