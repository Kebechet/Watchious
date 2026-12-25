import SwiftUI

// The taps, long presses and swipes that a page listens to on any control (View.cs).
struct GesturesModifier: ViewModifier {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.isEnabled) private var isEnabled

    func body(content: Content) -> some View {
        let isTapped = isEnabled && node.eventHandlerId("tapped") != nil
        let isLongPressed = isEnabled && node.eventHandlerId("longpressed") != nil
        let isSwiped = isEnabled && node.eventHandlerId("swiped") != nil
        let requiredTaps = node.attribute("NumberOfTapsRequired").flatMap(Int.init) ?? 1
        let longPress = LongPressGesture().onEnded { _ in dispatch("longpressed") }
        // From a shorter way on, SwiftUI would take the finger from the page before it scrolls or turns a tab.
        let swipe = DragGesture(minimumDistance: 24, coordinateSpace: .global).onEnded { drag in dispatch("swiped", value: direction(of: drag.translation)) }
        // Without the priority a Button under the finger would be clicked too. But a control in this one that listens itself goes first.
        let isFirstForLongPress = isLongPressed && !node.hasListener("longpressed")
        let isFirstForSwipe = isSwiped && !node.hasListener("swiped")
        content
            .background {
                // SwiftUI sees a tap only where something is drawn.
                if isTapped || isLongPressed || isSwiped {
                    Color.clear.contentShape(Rectangle())
                }
            }
            .gesture(TapGesture(count: requiredTaps).onEnded { dispatch("tapped") }, isEnabled: isTapped)
            .gesture(longPress, isEnabled: isLongPressed && !isFirstForLongPress)
            .highPriorityGesture(longPress, isEnabled: isFirstForLongPress)
            .gesture(swipe, isEnabled: isSwiped && !isFirstForSwipe)
            .highPriorityGesture(swipe, isEnabled: isFirstForSwipe)
    }

    // SwipeDirection.cs
    private func direction(of movement: CGSize) -> String {
        if abs(movement.width) > abs(movement.height) {
            return movement.width > 0 ? "Right" : "Left"
        }
        return movement.height > 0 ? "Down" : "Up"
    }

    private func dispatch(_ eventName: String, value: String? = nil) {
        guard let eventHandlerId = node.eventHandlerId(eventName) else {
            return
        }
        store.dispatch(eventHandlerId, eventName, value: value)
    }
}

extension UiNode {
    var isTappable: Bool {
        eventHandlerId("tapped") != nil
    }

    // Whether a control in this one listens to the event.
    fileprivate func hasListener(_ eventName: String) -> Bool {
        first { $0.eventHandlerId(eventName) != nil } != nil
    }
}
