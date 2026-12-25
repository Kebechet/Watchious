import SwiftUI

// The dimmed always-on screen. watchOS dims it by itself and stops what moves; IAmbientMode gets to know it from AppState.swift.

// A control that is private is a block there, like a text with SwiftUI's own privacySensitive, which leaves a toggle, a bar and a
// background as they are. One for a page's whole List would be too large, so its place stays empty.
struct PrivateModifier: ViewModifier {
    let node: UiNode
    @Environment(\.redactionReasons) private var redactionReasons

    func body(content: Content) -> some View {
        let isHidden = node.attribute("IsPrivate") == "true" && redactionReasons.contains(.privacy)
        content
            .opacity(isHidden ? 0 : 1)
            .overlay {
                if isHidden, !node.fillsPage {
                    RoundedRectangle(cornerRadius: 6).fill(.white.opacity(0.16))
                }
            }
    }
}

// The simulator never dims its screen. With this launch argument the app looks as if it did, also to C#:
// --watchious-ambient. The host's own tests switch it (GoldenRuntime.swift).
struct SimulatedAmbientModifier: ViewModifier {
    func body(content: Content) -> some View {
        #if targetEnvironment(simulator)
        let isAmbient = SimulatedAmbient.shared.isAmbient
        content
            .transformEnvironment(\.isLuminanceReduced) { isReduced in
                isReduced = isReduced || isAmbient
            }
            .transformEnvironment(\.redactionReasons) { reasons in
                if isAmbient {
                    reasons.insert(.privacy)
                }
            }
        #else
        content
        #endif
    }
}

#if targetEnvironment(simulator)
@MainActor
@Observable
final class SimulatedAmbient {
    static let shared = SimulatedAmbient()

    var isAmbient = ProcessInfo.processInfo.arguments.contains("--watchious-ambient")
}
#endif
