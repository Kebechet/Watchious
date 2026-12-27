import Accessibility
import SwiftUI
import WatchKit

// What VoiceOver says for a control and what UI tests find it by (View.cs).
struct AccessibilityModifier: ViewModifier {
    let node: UiNode

    func body(content: Content) -> some View {
        let description = node.attribute("Description") ?? ""
        let hint = node.attribute("Hint") ?? ""
        let automationId = node.attribute("AutomationId") ?? ""
        // Its content is made up. Only a Description can say that something loads.
        let isPlaceholder = node.isPlaceholder
        let isHeading = node.attribute("IsHeading") == "true" && !isPlaceholder
        let isTappable = node.isTappable && !isPlaceholder
        let isHidden = node.attribute("IsAccessibilityHidden") == "true" || (isPlaceholder && description.isEmpty)
        element(content, isUsed: !description.isEmpty || !hint.isEmpty || !automationId.isEmpty || isHeading || isTappable, isNamed: !description.isEmpty)
            .accessibilityLabel(Text(description), isEnabled: !description.isEmpty)
            .accessibilityHint(Text(hint), isEnabled: !hint.isEmpty && !isPlaceholder)
            .accessibilityAddTraits(isHeading ? .isHeader : [])
            .accessibilityAddTraits(isTappable ? .isButton : [])
            .accessibilityIdentifier(automationId, isEnabled: !automationId.isEmpty)
            .accessibilityHidden(isHidden, isEnabled: isHidden)
    }

    // SwiftUI gives what a stack gets to each control in it, unless it is an element itself.
    @ViewBuilder
    private func element(_ content: Content, isUsed: Bool, isNamed: Bool) -> some View {
        let isPlainCard = node.type == "Card" && !node.isCardButton
        if isPlainCard || (isUsed && node.isAccessibilityContainer) {
            let canPartsBeUsed = !node.isPlaceholder && (node.fillsPage || node.children.contains { $0.canBeUsed })
            content.accessibilityElement(children: canPartsBeUsed ? .contain : isNamed ? .ignore : isPlainCard || node.isTappable ? .combine : .contain)
        } else {
            content
        }
    }
}

extension UiNode {
    fileprivate var isAccessibilityContainer: Bool {
        ["VStack", "HStack", "ZStack", "Grid", "ViewThatFits", "LabeledContent", "ScrollView", "HorizontalScrollView", "List", "TabView"].contains(type)
    }

    // Whether there is something in the control that a finger can do something with.
    fileprivate var canBeUsed: Bool {
        !events.isEmpty || ["List", "ScrollView", "HorizontalScrollView", "TabView"].contains(type) || children.contains { $0.canBeUsed }
    }
}

// The user's settings for IAccessibilitySettings, as the bits of WatchOSAccessibilitySettings in C#.
final class WatchiousAccessibilitySettings: @unchecked Sendable {
    static let shared = WatchiousAccessibilitySettings()

    private(set) var bits: Int32 = 0

    // Before the app starts, and so before SwiftUI has an environment. WatchKit doesn't know the other two.
    @MainActor
    func readAtStart() {
        bits = Self.bits(
            reduceMotion: WKAccessibilityIsReduceMotionEnabled(), reduceTransparency: false, highContrast: false,
            voiceOver: WKAccessibilityIsVoiceOverRunning())
    }

    func update(_ newBits: Int32) {
        guard newBits != bits else {
            return
        }
        bits = newBits
        WatchiousEssentialsCallbacks.shared.accessibilitySettings?()
    }

    static func bits(reduceMotion: Bool, reduceTransparency: Bool, highContrast: Bool, voiceOver: Bool) -> Int32 {
        (reduceMotion ? 1 : 0) | (reduceTransparency ? 2 : 0) | (highContrast ? 4 : 0) | (voiceOver ? 8 : 0)
    }
}

struct AccessibilitySettingsReporter: ViewModifier {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.accessibilityReduceTransparency) private var reduceTransparency
    @Environment(\.colorSchemeContrast) private var contrast
    @Environment(\.accessibilityVoiceOverEnabled) private var voiceOver

    func body(content: Content) -> some View {
        let bits = WatchiousAccessibilitySettings.bits(
            reduceMotion: reduceMotion, reduceTransparency: reduceTransparency, highContrast: contrast == .increased, voiceOver: voiceOver)
        content.onChange(of: bits, initial: true) { _, bits in
            WatchiousAccessibilitySettings.shared.update(bits)
        }
    }
}

@_cdecl("watchious_accessibility_settings")
public func watchiousAccessibilitySettings() -> Int32 {
    WatchiousAccessibilitySettings.shared.bits
}

@_cdecl("watchious_accessibility_announce")
public func watchiousAccessibilityAnnounce(_ text: UnsafePointer<CChar>) {
    AccessibilityNotification.Announcement(String(cString: text)).post()
}
