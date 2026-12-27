import SwiftUI

// How a control gets to its new look (View.Animation in C#), and how it comes and goes (View.Transition). With the watch's setting for
// less motion, and on the dimmed screen, everything changes at once.

extension EnvironmentValues {
    var canMove: Bool {
        !accessibilityReduceMotion && !isLuminanceReduced
    }
}

extension Animation {
    // Animation.Default in C#.
    static let watchiousDefault = Animation.spring(duration: 0.5, bounce: 0)
}

extension UiNode {
    // "EaseInOut 4", or "Spring 0.5 0" with its bounce.
    func animation(_ name: String = "Animation") -> Animation? {
        attribute(name).map { parseAnimation($0, of: name) }
    }

    func parseAnimation(_ value: String, of name: String) -> Animation {
        let parts = value.split(separator: " ")
        if let seconds = parts.dropFirst().first.flatMap({ Double($0) }) {
            switch parts[0] {
            case "Linear":
                return .linear(duration: seconds)
            case "EaseIn":
                return .easeIn(duration: seconds)
            case "EaseOut":
                return .easeOut(duration: seconds)
            case "EaseInOut":
                return .easeInOut(duration: seconds)
            case "Spring":
                return .spring(duration: seconds, bounce: parts.dropFirst(2).first.flatMap { Double($0) } ?? 0)
            default:
                break
            }
        }
        reportUnknownValue(value, of: name, on: type)
        return .watchiousDefault
    }

    // What an Animation is for in the control itself. Its opacity, and a background without a shape of the control's, are around it
    // (ViewPropertiesModifier).
    fileprivate var look: [String?] {
        [attributes["TextColor"], attributes["TintColor"], drawsOwnBackground ? attributes["Background"] : nil]
            + movingValues.map { attributes[$0] }
    }

    private var movingValues: [String] {
        switch type {
        case "ProgressView", "Gauge":
            return ["Value", "From", "Through"]
        case "Shape":
            return ["Geometry", "Fill", "Stroke", "StrokeThickness"]
        default:
            return []
        }
    }

    fileprivate var hasTransition: Bool {
        transitionOwner.attributes["Transition"] != nil
    }

    // The control in a row of a Grid or a List that has one.
    fileprivate var transitionOwner: UiNode {
        type == "GridRow" || type == "SwipeView" ? children.first { $0.attributes["Transition"] != nil } ?? self : self
    }

    var transition: AnyTransition {
        let kinds = flags("Transition", known: ["Opacity", "Scale", "Slide"])
        return [("Opacity", AnyTransition.opacity), ("Scale", .scale), ("Slide", .slide)].reduce(.identity) { transition, kind in
            kinds.contains(kind.0) ? transition.combined(with: kind.1) : transition
        }
    }
}

// Without an Animation the look changes at once, also when something else around the control moves.
struct LookModifier: ViewModifier {
    let node: UiNode
    @Environment(\.canMove) private var canMove

    func body(content: Content) -> some View {
        content.animation(canMove ? node.animation() : nil, value: node.look)
    }
}

// SwiftUI would draw the old and the new text over each other for as long as the Animation takes, so another text is there at once, unless
// its digits roll.
struct TextChangeModifier: ViewModifier {
    let text: Text
    let animation: Animation?
    // What the digits say.
    let number: Double?
    @Environment(\.canMove) private var canMove

    func body(content: Content) -> some View {
        if let number {
            content
                .contentTransition(.numericText(value: number))
                .animation(canMove ? animation ?? .watchiousDefault : nil, value: text)
        } else {
            content.animation(nil, value: text)
        }
    }
}

// Beside a ring or a bar that moves.
struct ChangingText: View {
    let text: String

    init(_ text: String) {
        self.text = text
    }

    var body: some View {
        Text(text).modifier(TextChangeModifier(text: Text(text), animation: nil, number: nil))
    }
}

extension UiNode {
    var hasRollingDigits: Bool {
        switch attribute("ContentTransition") {
        case "NumericText":
            return true
        case "Identity", nil:
            return false
        case let transition?:
            reportUnknownValue(transition, of: "ContentTransition", on: type)
            return false
        }
    }
}

// The digits of a text as one number, which is enough to tell which one of two times or prices is larger.
func number(in text: String) -> Double {
    let digits = Double(text.compactMap(\.wholeNumberValue).map(String.init).joined()) ?? 0
    // An Arabic minus comes after a mark that isn't shown.
    let first = text.unicodeScalars.first { !$0.properties.isWhitespace && $0.properties.generalCategory != .format }
    return first == "-" || first == "\u{2212}" ? -digits : digits
}

extension View {
    // Of a container: they make room for one with a Transition that comes or goes.
    func animatesChildren(_ nodes: [UiNode]) -> some View {
        modifier(ChildrenModifier(nodes: nodes))
    }
}

extension UiNode {
    // The ones that can have a Transition. Of a List, also the rows in its sections.
    var movingChildren: [UiNode] {
        switch type {
        case "NavigationStack", "TabView", "ViewThatFits":
            return []
        case "List":
            return placedChildren.flatMap { $0.type == "Section" ? [$0] + $0.placedChildren : [$0] }
        default:
            return placedChildren
        }
    }
}

private struct ChildrenModifier: ViewModifier {
    let nodes: [UiNode]
    @State private var shown = ShownChildren()
    @Environment(\.canMove) private var canMove

    func body(content: Content) -> some View {
        content.animation(shown.animation(for: nodes, canMove: canMove), value: nodes.map(\.id))
    }
}

// Remembers which children there were, to find the ones that come and go.
@MainActor
private final class ShownChildren {
    private var nodes: [UiNode]?
    private var animation: Animation?

    func animation(for newNodes: [UiNode], canMove: Bool) -> Animation? {
        let newIds = Set(newNodes.map(\.id))
        let ids = Set((nodes ?? newNodes).map(\.id))
        if nodes == nil || newIds != ids {
            let added = newNodes.filter { !ids.contains($0.id) && $0.hasTransition }
            // After an action that deletes it, a row always goes smoothly.
            let removed = (nodes ?? []).filter { !newIds.contains($0.id) && ($0.hasTransition || $0.type == "SwipeView") }
            animation = (added + removed).first.map { $0.transitionOwner.animation() ?? .watchiousDefault }
            nodes = newNodes
        }
        return canMove ? animation : nil
    }
}
