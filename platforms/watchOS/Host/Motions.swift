import SwiftUI

// A control that is drawn larger, turned or away from its place (View.Scale, Rotation, TranslationX and TranslationY in C#), and what it
// does again and again (View.RepeatingAnimation). Its place in the layout stays as it is.

extension UiNode {
    func motion(_ kind: String, canMove: Bool) -> Animation {
        Animation(ReplacingAnimation(animation: canMove ? motionAnimation(kind) : nil))
    }

    // How C#'s ScaleToAsync and the others get there: "Scale Linear 0.25, Rotation Spring 0.5 0". Else it is the control's Animation.
    private func motionAnimation(_ kind: String) -> Animation? {
        let motions = attribute("Motion")?.components(separatedBy: ", ") ?? []
        guard let motion = motions.first(where: { $0.hasPrefix("\(kind) ") }) else {
            return animation()
        }
        return parseAnimation(String(motion.dropFirst(kind.count + 1)), of: "Motion")
    }

    // "1.5 90 0 -10": the scale, the rotation in degrees and the translation.
    fileprivate var transform: ControlTransform {
        guard let value = attribute("Transform") else {
            return ControlTransform()
        }
        let numbers = value.split(separator: " ").compactMap { Double($0) }
        guard numbers.count == 4 else {
            reportUnknownValue(value, of: "Transform", on: type)
            return ControlTransform()
        }
        return ControlTransform(scale: numbers[0], rotation: numbers[1], x: numbers[2], y: numbers[3])
    }

    // "Pulse 1 1.2": its kind, the seconds of a round, and how large or visible the control is halfway.
    fileprivate var repeatingAnimation: RepeatingAnimation? {
        guard let value = attribute("RepeatingAnimation") else {
            return nil
        }
        let parts = value.split(separator: " ")
        guard let kind = parts.first.flatMap({ RepeatingAnimation.Kind(rawValue: String($0)) }), let seconds = parts.dropFirst().first.flatMap({ Double($0) }) else {
            reportUnknownValue(value, of: "RepeatingAnimation", on: type)
            return nil
        }
        return RepeatingAnimation(kind: kind, seconds: seconds, amount: parts.dropFirst(2).first.flatMap { Double($0) } ?? 1)
    }
}

// Goes on from where the control is, as on Wear OS, or is there at once without an animation. SwiftUI would add what is left of the
// motion before to the new one, and a long one would still move the control when C# has long sent it elsewhere.
private struct ReplacingAnimation: CustomAnimation {
    let animation: Animation?

    // The value is the whole way, from where the first of the motions started.
    func animate<V: VectorArithmetic>(value: V, time: TimeInterval, context: inout AnimationContext<V>) -> V? {
        let start = context.state[MotionStartKey<V>.self]
        guard let animation, let way = animation.animate(value: value - start.way, time: time - start.time, context: &context) else {
            return nil
        }
        return start.way + way
    }

    // The time goes on from the first motion, too.
    func shouldMerge<V: VectorArithmetic>(previous: Animation, value: V, time: TimeInterval, context: inout AnimationContext<V>) -> Bool {
        let way = previous.animate(value: value, time: time, context: &context) ?? value
        context.state = AnimationState()
        context.state[MotionStartKey<V>.self] = MotionStart(way: way, time: time)
        return true
    }
}

private struct MotionStart<V: VectorArithmetic> {
    var way = V.zero
    var time: TimeInterval = 0
}

private struct MotionStartKey<V: VectorArithmetic>: AnimationStateKey {
    static var defaultValue: MotionStart<V> { MotionStart() }
}

private struct ControlTransform {
    var scale = 1.0
    var rotation = 0.0
    var x = 0.0
    var y = 0.0
}

private struct RepeatingAnimation {
    enum Kind: String {
        case pulse = "Pulse"
        case fade = "Fade"
        case spin = "Spin"
    }

    let kind: Kind
    let seconds: Double
    let amount: Double
}

// Never left out, as another modifier around the control would give it a new identity.
struct TransformModifier: ViewModifier {
    let node: UiNode
    @State private var round = Round()
    @Environment(\.canMove) private var canMove

    func body(content: Content) -> some View {
        let transform = node.transform
        content
            .animation(node.motion("Scale", canMove: canMove)) {
                $0.scaleEffect(transform.scale)
            }
            .animation(node.motion("Rotation", canMove: canMove)) {
                $0.rotationEffect(.degrees(transform.rotation))
            }
            .animation(node.motion("Translation", canMove: canMove)) {
                $0.offset(x: transform.x, y: transform.y)
            }
            .scaleEffect(round.scale)
            .opacity(round.opacity)
            .rotationEffect(.degrees(round.rotation))
            .background {
                if canMove, node.attribute("RepeatingAnimation") != nil {
                    RoundsView(node: node, round: $round)
                }
            }
    }
}

// How the control looks on top of all else at one end of a round.
private struct Round: Equatable {
    var scale = 1.0
    var opacity = 1.0
    var rotation = 0.0
}

// Goes from one end of a round to the other, for as long as it is on the screen. SwiftUI draws the way there. A repeatForever would keep
// its first pace, and this one takes the node's for each half of a round.
private struct RoundsView: View {
    let node: UiNode
    @Binding var round: Round
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        Color.clear
            .task(id: scenePhase == .active) {
                if scenePhase == .active {
                    await run()
                }
                withAnimation(Animation(ReplacingAnimation(animation: nil))) {
                    round = Round()
                }
            }
    }

    private func run() async {
        let clock = ContinuousClock()
        var next = clock.now
        var isAway = false
        while !Task.isCancelled, let animation = node.repeatingAnimation {
            let seconds = animation.kind == .spin ? animation.seconds : animation.seconds / 2
            isAway.toggle()
            withAnimation(animation.kind == .spin ? .linear(duration: seconds) : .easeInOut(duration: seconds)) {
                switch animation.kind {
                case .pulse:
                    round = Round(scale: isAway ? animation.amount : 1)
                case .fade:
                    round = Round(opacity: isAway ? animation.amount : 1)
                case .spin:
                    round = Round(rotation: round.rotation + 360)
                }
            }
            // From when it should have started, so that no time is lost between two of them.
            next = max(next + .seconds(seconds), clock.now)
            try? await clock.sleep(until: next)
        }
    }
}
