import CoreMotion
import Foundation

// What the user is doing for Watchious.ActivityRecognition (watchOS/CoreMotionActivities.cs).

// The activities as bits, since Core Motion can tell several at once (PlatformActivities.FromApple), CMMotionActivityConfidence, and the
// seconds since 1970 when it started.
public typealias WatchiousActivityCallback = @convention(c) (Int32, Int32, Double) -> Void

private final class WatchiousActivities: @unchecked Sendable {
    static let shared = WatchiousActivities()

    private let manager = CMMotionActivityManager()
    private let queue: OperationQueue = {
        let queue = OperationQueue()
        queue.name = "watchious.activities"
        queue.maxConcurrentOperationCount = 1
        return queue
    }()

    func start(_ received: @escaping WatchiousActivityCallback) {
        manager.startActivityUpdates(to: queue) { activity in
            guard let activity else {
                return
            }
            let kinds = [activity.stationary, activity.walking, activity.running, activity.automotive, activity.cycling]
            let bits = kinds.enumerated().reduce(Int32(0)) { bits, kind in kind.element ? bits | 1 << Int32(kind.offset) : bits }
            received(bits, Int32(activity.confidence.rawValue), activity.startDate.timeIntervalSince1970)
        }
    }

    func stop() {
        manager.stopActivityUpdates()
    }
}

@_cdecl("watchious_activity_is_supported")
public func watchiousActivityIsSupported() -> Int32 {
    CMMotionActivityManager.isActivityAvailable() ? 1 : 0
}

@_cdecl("watchious_activity_start")
public func watchiousActivityStart(_ received: @escaping WatchiousActivityCallback) {
    WatchiousActivities.shared.start(received)
}

@_cdecl("watchious_activity_stop")
public func watchiousActivityStop() {
    WatchiousActivities.shared.stop()
}
