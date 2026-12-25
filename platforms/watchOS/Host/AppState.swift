import SwiftUI

// The scene phase and the dimmed always-on display, as RootView sees them, for IAppLifecycle and IAmbientMode.
// Phases are Watchious.Essentials.AppState's values: 0 active, 1 inactive, 2 background.
final class WatchiousAppState: @unchecked Sendable {
    static let shared = WatchiousAppState()

    private(set) var phase: Int32 = 2
    private(set) var isLuminanceReduced = false
    // Only touched on the main thread.
    private var minuteTimer: Timer?

    func update(phase scenePhase: ScenePhase) {
        let value: Int32
        switch scenePhase {
        case .active:
            value = 0
        case .inactive:
            value = 1
        case .background:
            value = 2
        @unknown default:
            value = 1
        }
        guard value != phase else {
            return
        }
        phase = value
        if scenePhase == .active {
            WatchiousRuntimeSession.shared.appBecameActive()
        }
        WatchiousEssentialsCallbacks.shared.appState?(value)
    }

    func update(isLuminanceReduced isReduced: Bool) {
        guard isReduced != isLuminanceReduced else {
            return
        }
        isLuminanceReduced = isReduced
        WatchiousEssentialsCallbacks.shared.ambient?(isReduced ? 1 : 0)
        minuteTimer?.invalidate()
        minuteTimer = isReduced ? startMinuteTimer() : nil
    }

    // For IAmbientMode.AmbientTick, with each new minute. It only runs while the app does, which it does on the dimmed screen as long as it
    // has a session. SwiftUI's TimelineView goes on without one, but draws all of the next minutes at once, before C# can answer.
    private func startMinuteTimer() -> Timer {
        let nextMinute = Date(timeIntervalSinceReferenceDate: (Date.timeIntervalSinceReferenceDate / 60).rounded(.down) * 60 + 60)
        let timer = Timer(fire: nextMinute, interval: 60, repeats: true) { _ in
            WatchiousEssentialsCallbacks.shared.ambientTick?()
        }
        RunLoop.main.add(timer, forMode: .common)
        return timer
    }
}

@_cdecl("watchious_app_state")
public func watchiousAppState() -> Int32 {
    WatchiousAppState.shared.phase
}

@_cdecl("watchious_is_luminance_reduced")
public func watchiousIsLuminanceReduced() -> Int32 {
    WatchiousAppState.shared.isLuminanceReduced ? 1 : 0
}
