import SwiftUI

// A List's row in a SwipeView (SwipeView.cs), whose actions a swipe to the side shows.
struct SwipeActionsModifier: ViewModifier {
    // Nil for a row without them.
    let swipeView: UiNode?
    let store: WatchiousStore
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.redactionReasons) private var redactionReasons
    @Environment(\.appTheme) private var theme

    func body(content: Content) -> some View {
        let trailing = actions("RightItems")
        let leading = actions("LeftItems")
        content
            .swipeActions(edge: .trailing) {
                buttons(trailing)
            }
            .swipeActions(edge: .leading) {
                buttons(leading)
            }
    }

    // Read here, and not once the user swipes, so that SwiftUI sees their changes.
    private func actions(_ side: String) -> [SwipeAction] {
        guard let swipeView, isEnabled, !redactionReasons.contains(.placeholder), !swipeView.onlyControl.isPlaceholder else {
            return []
        }
        return swipeView.children
            .filter { $0.type == side }
            .flatMap(\.children)
            .filter { $0.type == "SwipeItem" && !$0.isInvisible }
            .map { SwipeAction(item: $0, in: theme) }
    }

    private func buttons(_ actions: [SwipeAction]) -> some View {
        ForEach(actions) { action in
            Button {
                if let eventHandlerId = action.item.eventHandlerId("click") {
                    store.dispatch(eventHandlerId, "click", value: nil)
                }
            } label: {
                label(of: action)
                    .foregroundStyle(ifSet: action.textColor)
            }
            // Not a button with the role of a deletion: SwiftUI takes the row away at once then, also when the page asks first whether to
            // delete it, or can't.
            .tint(action.color)
            .accessibilityIdentifier(action.automationId, isEnabled: !action.automationId.isEmpty)
        }
    }

    @ViewBuilder
    private func label(of action: SwipeAction) -> some View {
        if let symbolName = action.symbolName {
            Label(action.text, systemImage: symbolName)
        } else {
            Text(action.text)
        }
    }
}

private struct SwipeAction: Identifiable {
    let item: UiNode
    let text: String
    let symbolName: String?
    // Nil is SwiftUI's own.
    let color: Color?
    let textColor: Color?
    let automationId: String

    var id: UInt32 { item.id }

    init(item: UiNode, in theme: AppTheme) {
        self.item = item
        text = item.attribute("Text") ?? ""
        symbolName = item.shownSymbolName
        let ownColor = item.attribute("IsDestructive") == "true" ? theme.color("Error") : nil
        color = item.attribute("Background").flatMap { theme.color(Substring($0)) } ?? ownColor
        textColor = item.textColor(in: theme)
        automationId = item.attribute("AutomationId") ?? ""
    }
}

extension UiNode {
    // Of a SwipeView or of an item of a Virtualize. One control is the row itself, with its place and its background. Several are a stack.
    var onlyControl: UiNode {
        let controls = placedChildren
        return controls.count == 1 ? controls[0] : self
    }

    // Nil where the text stands in for a symbol that this watchOS doesn't have.
    var shownSymbolName: String? {
        symbolName.flatMap { UIImage(systemName: $0) != nil || attribute("Text") == nil ? $0 : nil }
    }
}
