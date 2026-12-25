import Accessibility
import SwiftUI

// What VoiceOver says for a control and what UI tests find it by (View.cs).
struct AccessibilityModifier: ViewModifier {
    let node: UiNode

    func body(content: Content) -> some View {
        let description = node.attribute("Description") ?? ""
        let hint = node.attribute("Hint") ?? ""
        let automationId = node.attribute("AutomationId") ?? ""
        let isHeading = node.attribute("IsHeading") == "true"
        element(content, isUsed: !description.isEmpty || !hint.isEmpty || !automationId.isEmpty || isHeading || node.isTappable, isNamed: !description.isEmpty)
            .accessibilityLabel(Text(description), isEnabled: !description.isEmpty)
            .accessibilityHint(Text(hint), isEnabled: !hint.isEmpty)
            .accessibilityAddTraits(isHeading ? .isHeader : [])
            .accessibilityAddTraits(node.isTappable ? .isButton : [])
            .accessibilityIdentifier(automationId, isEnabled: !automationId.isEmpty)
            .accessibilityHidden(node.attribute("IsAccessibilityHidden") == "true", isEnabled: node.attribute("IsAccessibilityHidden") == "true")
    }

    // SwiftUI gives what a stack gets to each control in it, unless it is an element itself.
    @ViewBuilder
    private func element(_ content: Content, isUsed: Bool, isNamed: Bool) -> some View {
        let isPlainCard = node.type == "Card" && !node.isCardButton
        if isPlainCard || (isUsed && node.isAccessibilityContainer) {
            let canPartsBeUsed = node.fillsPage || node.children.contains { $0.canBeUsed }
            content.accessibilityElement(children: canPartsBeUsed ? .contain : isNamed ? .ignore : isPlainCard || node.isTappable ? .combine : .contain)
        } else {
            content
        }
    }
}

extension UiNode {
    fileprivate var isAccessibilityContainer: Bool {
        ["VStack", "HStack", "ZStack", "Grid", "ViewThatFits", "LabeledContent", "ScrollView", "List", "TabView"].contains(type)
    }

    // Whether there is something in the control that a finger can do something with.
    fileprivate var canBeUsed: Bool {
        !events.isEmpty || type == "List" || type == "ScrollView" || type == "TabView" || children.contains { $0.canBeUsed }
    }
}

@_cdecl("watchious_accessibility_announce")
public func watchiousAccessibilityAnnounce(_ text: UnsafePointer<CChar>) {
    AccessibilityNotification.Announcement(String(cString: text)).post()
}
