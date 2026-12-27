import SwiftUI

// The focus of a control that the crown turns (FocusableView.cs): the user gives it the crown with a touch, and C# with IsFocused.
struct CrownFocus: ViewModifier {
    let node: UiNode
    let store: WatchiousStore
    let isFocused: FocusState<Bool>.Binding
    // What C# knows, from its own attribute or from the last event. An answer to an event doesn't move the crown.
    @State private var isKnown = false

    func body(content: Content) -> some View {
        let isWanted = node.attribute("IsFocused") == "true"
        content
            .focused(isFocused)
            .onChange(of: isFocused.wrappedValue, initial: true) { _, isFocused in
                guard isFocused != isKnown, let eventHandlerId = node.eventHandlerId("focuschanged") else {
                    return
                }
                isKnown = isFocused
                store.dispatch(eventHandlerId, "focuschanged", value: String(isFocused))
            }
            .task(id: isWanted) {
                if isWanted != isKnown {
                    isKnown = isWanted
                    isFocused.wrappedValue = isWanted
                }
            }
    }
}
