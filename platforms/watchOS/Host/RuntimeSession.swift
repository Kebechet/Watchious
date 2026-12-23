import Foundation
import WatchKit

// The app's extended runtime session, which keeps it running after the user lowers the wrist: for IRuntimeSession, and for
// IDeviceDisplay.KeepScreenOn. watchOS allows an app one at a time, so the two share it. Its kind comes from the app's
// Info.plist (WKBackgroundModes), and App Store review checks that the app is that kind of app. Main thread only.
final class WatchiousRuntimeSession: NSObject, WKExtendedRuntimeSessionDelegate, @unchecked Sendable {
    static let shared = WatchiousRuntimeSession()

    // The events of watchious_essentials_set_callbacks' session callback.
    private enum Event {
        static let started: Int32 = 1
        static let expiring: Int32 = 2
        static let ended: Int32 = 3
    }

    // The values of Watchious.Essentials.RuntimeSessionKind. A SmartAlarm can't keep the screen on.
    private static let modes = ["self-care", "mindfulness", "physical-therapy", "alarm"]
    private static let errorBase: Int32 = 100
    private static let recoveryTime: TimeInterval = 5

    private var session: WKExtendedRuntimeSession?
    private var keepsScreenOn = false
    // For IRuntimeSession.
    private var isRequested = false
    private var startToken: Int64?
    // An alarm that C# stopped while the app wasn't active, which watchOS refuses.
    private var stopsWhenActive = false
    private var hasBeenActive = false

    let kind: Int32 = {
        let declared = Bundle.main.object(forInfoDictionaryKey: "WKBackgroundModes") as? [String] ?? []
        return Int32(WatchiousRuntimeSession.modes.firstIndex { declared.contains($0) } ?? -1)
    }()

    var canKeepScreenOn: Bool {
        kind >= 0 && WatchiousRuntimeSession.modes[Int(kind)] != "alarm"
    }

    // True from the start until the session ends, by itself or through keepScreenOn(false).
    var isKeptOn: Bool {
        guard let session else {
            return false
        }
        return keepsScreenOn && session.state != .invalid
    }

    func keepScreenOn(_ isOn: Bool) {
        keepsScreenOn = isOn
        if isOn {
            if session == nil {
                create().start()
            }
        } else if !isRequested {
            end()
        }
    }

    func start(_ token: Int64) {
        isRequested = true
        if let session, session.state == .running {
            WatchiousEssentialsCallbacks.shared.complete(token, 0)
            return
        }
        startToken = token
        if session == nil {
            create().start()
        }
    }

    func schedule(_ token: Int64, at date: Date) {
        isRequested = true
        startToken = token
        let session = create()
        session.start(at: date)
        awaitScheduled(session, checksLeft: 100)
    }

    // watchOS reports a session that it refuses, and says nothing about one that it takes. The state follows a moment later.
    private func awaitScheduled(_ session: WKExtendedRuntimeSession, checksLeft: Int) {
        guard self.session === session, let token = startToken else {
            return
        }
        if session.state == .scheduled || session.state == .running {
            startToken = nil
            WatchiousEssentialsCallbacks.shared.complete(token, 0)
        } else if checksLeft == 0 {
            stop()
            WatchiousEssentialsCallbacks.shared.complete(token, Self.errorBase)
        } else {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.05) {
                self.awaitScheduled(session, checksLeft: checksLeft - 1)
            }
        }
    }

    func stop() {
        isRequested = false
        startToken = nil
        if !keepsScreenOn {
            end()
        }
    }

    func ring(_ haptic: WKHapticType, every interval: TimeInterval) {
        session?.notifyUser(hapticType: haptic) { _ in interval }
    }

    func appBecameActive() {
        if stopsWhenActive {
            end()
        }
        if !hasBeenActive {
            hasBeenActive = true
            DispatchQueue.main.asyncAfter(deadline: .now() + Self.recoveryTime) {
                self.reportLostSession()
            }
        }
    }

    // watchOS gives a session that an earlier process scheduled back right after the launch (resume). It forgets one when the
    // app is updated, and C# still waits for it then. C# ignores this when it waits for none.
    private func reportLostSession() {
        if !isRequested {
            WatchiousEssentialsCallbacks.shared.session?(Event.ended, Self.errorBase)
        }
    }

    // From an earlier process of the app: a scheduled session, or one that runs already. watchOS ends it without a delegate.
    func resume(_ session: WKExtendedRuntimeSession) {
        self.session = session
        session.delegate = self
        isRequested = true
    }

    private func create() -> WKExtendedRuntimeSession {
        end()
        let session = WKExtendedRuntimeSession()
        session.delegate = self
        self.session = session
        return session
    }

    private func end() {
        // "Once a scheduled session has been started, it can only be invalidated while the app is active."
        if let session, session.state == .running, !canKeepScreenOn, WKApplication.shared().applicationState != .active {
            stopsWhenActive = true
            return
        }
        stopsWhenActive = false
        let ended = session
        session = nil
        ended?.invalidate()
    }

    // The reason, or an error's code after errorBase.
    private static func result(
        of session: WKExtendedRuntimeSession,
        _ reason: WKExtendedRuntimeSessionInvalidationReason,
        _ error: NSError?
    ) -> Int32 {
        guard let error else {
            return Int32(reason.rawValue)
        }
        // A session whose time is up can also end with an error of the system's own (RBSAssertionErrorDomain).
        if let expirationDate = session.expirationDate, expirationDate <= Date() {
            return Int32(WKExtendedRuntimeSessionInvalidationReason.expired.rawValue)
        }
        return error.domain == WKExtendedRuntimeSessionErrorDomain ? errorBase + Int32(error.code) : errorBase
    }

    func extendedRuntimeSessionDidStart(_ extendedRuntimeSession: WKExtendedRuntimeSession) {
        DispatchQueue.main.async {
            guard self.session === extendedRuntimeSession, self.isRequested else {
                return
            }
            if let token = self.startToken {
                self.startToken = nil
                WatchiousEssentialsCallbacks.shared.complete(token, 0)
            } else {
                WatchiousEssentialsCallbacks.shared.session?(Event.started, 0)
            }
        }
    }

    func extendedRuntimeSessionWillExpire(_ extendedRuntimeSession: WKExtendedRuntimeSession) {
        DispatchQueue.main.async {
            if self.session === extendedRuntimeSession, self.isRequested {
                WatchiousEssentialsCallbacks.shared.session?(Event.expiring, 0)
            }
        }
    }

    func extendedRuntimeSession(
        _ extendedRuntimeSession: WKExtendedRuntimeSession,
        didInvalidateWith reason: WKExtendedRuntimeSessionInvalidationReason,
        error: Error?
    ) {
        if let error {
            hostLog.error("The extended runtime session ended: \(error.localizedDescription, privacy: .public)")
        }
        let result = Self.result(of: extendedRuntimeSession, reason, error as NSError?)
        DispatchQueue.main.async {
            guard self.session === extendedRuntimeSession else {
                return
            }
            let token = self.startToken
            let wasRequested = self.isRequested
            self.session = nil
            self.stopsWhenActive = false
            self.startToken = nil
            self.keepsScreenOn = false
            self.isRequested = false
            if let token {
                WatchiousEssentialsCallbacks.shared.complete(token, result == 0 ? Self.errorBase : result)
            } else if wasRequested {
                WatchiousEssentialsCallbacks.shared.session?(Event.ended, result)
            }
        }
    }
}

@_cdecl("watchious_display_is_kept_on")
public func watchiousDisplayIsKeptOn() -> Int32 {
    onMainThreadSync {
        WatchiousRuntimeSession.shared.isKeptOn ? 1 : 0
    }
}

// 0 when done, 2 when the app's Info.plist declares no session that can keep it on the screen.
@_cdecl("watchious_display_keep_on")
public func watchiousDisplayKeepOn(_ isOn: Int32) -> Int32 {
    onMainThreadSync {
        if isOn != 0 && !WatchiousRuntimeSession.shared.canKeepScreenOn {
            return 2
        }
        WatchiousRuntimeSession.shared.keepScreenOn(isOn != 0)
        return 0
    }
}

// A Watchious.Essentials.RuntimeSessionKind, or -1 without one.
@_cdecl("watchious_session_kind")
public func watchiousSessionKind() -> Int32 {
    WatchiousRuntimeSession.shared.kind
}

// Completes with 0, an invalidation reason, or 100 and more for an error's code. A startAt of 0 starts it now.
@_cdecl("watchious_session_start")
public func watchiousSessionStart(_ token: Int64, _ startAt: Double) {
    DispatchQueue.main.async {
        if startAt > 0 {
            WatchiousRuntimeSession.shared.schedule(token, at: Date(timeIntervalSince1970: startAt))
        } else {
            WatchiousRuntimeSession.shared.start(token)
        }
    }
}

@_cdecl("watchious_session_stop")
public func watchiousSessionStop() {
    onMainThreadSync {
        WatchiousRuntimeSession.shared.stop()
    }
}

@_cdecl("watchious_session_ring")
public func watchiousSessionRing(_ feedback: Int32, _ interval: Double) {
    onMainThreadSync {
        WatchiousRuntimeSession.shared.ring(watchiousHapticType(feedback), every: interval)
    }
}
