import SwiftUI

// The range of a control's Value and the steps in it, under the names that the control has for them in C#.
struct SteppedRange: Equatable {
    let minimum: Double
    let maximum: Double
    let step: Double

    init(minimum: Double, maximum: Double, step: Double) {
        self.minimum = minimum
        self.maximum = maximum
        self.step = step
    }

    init(of node: UiNode, _ minimumName: String, _ maximumName: String, _ stepName: String) {
        minimum = node.attribute(minimumName).flatMap(Double.init) ?? 0
        maximum = max(node.attribute(maximumName).flatMap(Double.init) ?? minimum, minimum)
        step = node.attribute(stepName).flatMap(Double.init).flatMap { $0 > 0 ? $0 : nil } ?? 1
    }

    var isEmpty: Bool {
        minimum == maximum
    }

    // For SwiftUI's controls, which can't have an empty one.
    var bounds: ClosedRange<Double> {
        minimum...(isEmpty ? minimum + step : maximum)
    }

    // How many steps there are. The last one is a smaller one if they don't end at the maximum.
    var count: Double {
        ((maximum - minimum) / step - 1e-9).rounded(.up)
    }

    func value(_ steps: Double, from value: Double) -> Double {
        let position = value >= maximum ? count : ((value - minimum) / step).rounded()
        return rounded(min(max(minimum + (position + steps) * step, minimum), maximum))
    }

    // For a control that changes the value by itself: at least one step, however little it was.
    func value(from value: Double, toward newValue: Double) -> Double {
        let steps = ((newValue - value) / step).rounded()
        return self.value(steps == 0 ? (newValue > value ? 1 : -1) : steps, from: value)
    }
}

// Steps of 0.1 would otherwise add up to values like 0.30000000000000004.
private func rounded(_ value: Double) -> Double {
    (value * 1e9).rounded() / 1e9
}

// A control whose Value the crown or a finger changes. While it does, C#'s answers to earlier steps arrive after newer steps and would
// set the value back: the control keeps its own value until it has rested for a moment, then follows C# again.
struct SteppedValueView<Content: View>: View {
    let node: UiNode
    let store: WatchiousStore
    // As C# sent it last.
    let sentValue: Double
    let eventName: String
    let text: (Double) -> String
    @ViewBuilder let content: (Binding<Double>) -> Content

    @State private var value: Double
    // The value C# knows, from it or from the last change sent to it; a change of value to anything else is the user's.
    @State private var knownValue: Double
    @State private var lastChange = Date.distantPast
    @State private var isChanging = false

    init(node: UiNode, store: WatchiousStore, minimum: Double, @ViewBuilder content: @escaping (Binding<Double>) -> Content) {
        self.init(
            node: node, store: store, sentValue: node.attribute("Value").flatMap(Double.init) ?? minimum, eventName: "changed",
            text: { String($0) }, content: content)
    }

    init(
        node: UiNode, store: WatchiousStore, sentValue: Double, eventName: String, text: @escaping (Double) -> String,
        @ViewBuilder content: @escaping (Binding<Double>) -> Content
    ) {
        self.node = node
        self.store = store
        self.sentValue = sentValue
        self.eventName = eventName
        self.text = text
        self.content = content
        _value = State(initialValue: sentValue)
        _knownValue = State(initialValue: rounded(sentValue))
    }

    var body: some View {
        content($value)
            .onChange(of: value) { _, newValue in
                let changed = rounded(newValue)
                guard changed != knownValue, let eventHandlerId = node.eventHandlerId(eventName) else {
                    return
                }
                knownValue = changed
                lastChange = .now
                isChanging = true
                store.dispatch(eventHandlerId, eventName, value: text(changed))
            }
            .task(id: Sync(sentValue: sentValue, lastChange: lastChange)) {
                let rest = lastChange.addingTimeInterval(0.5).timeIntervalSinceNow
                if rest > 0 {
                    do {
                        try await Task.sleep(for: .seconds(rest))
                    } catch {
                        return
                    }
                }
                // Rounded as a change is, so that C#'s value itself (0.1 + 0.2, say) doesn't count as one.
                knownValue = rounded(sentValue)
                value = sentValue
                if isChanging {
                    isChanging = false
                    if let eventHandlerId = node.eventHandlerId("idle") {
                        store.dispatch(eventHandlerId, "idle", value: nil)
                    }
                }
            }
    }

    private struct Sync: Equatable {
        let sentValue: Double
        let lastChange: Date
    }
}
