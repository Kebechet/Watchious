import Foundation
import UserNotifications
import WatchKit
#if WATCHIOUS_LOCATION
import CoreLocation
#endif
#if WATCHIOUS_MICROPHONE
import AVFAudio
#endif
#if WATCHIOUS_BLUETOOTH
import CoreBluetooth
#endif

// IPermissions: what the user allows the app. Each function completes with Apple's own number for the state, which
// WatchOSPermissionStatus.cs reads.
//
// Left out is what the app's Info.plist has no text for (host-permission-flags.sh): App Store Connect refuses an app whose code asks
// for something without that text (ITMS-90683).

// WatchOSPermission in WatchOSPermissions.cs
private enum WatchiousPermission: Int32 {
    case locationWhenInUse = 0
    case locationAlways = 1
    case notifications = 2
    case microphone = 3
    case bluetooth = 4
    case motion = 5
}

private let notDeclared: Int32 = -1

private typealias Answer = @Sendable (Int32) -> Void

@_cdecl("watchious_permission_status")
public func watchiousPermissionStatus(_ permission: Int32, _ token: Int64) {
    readStatus(of: WatchiousPermission(rawValue: permission)) { status in
        WatchiousEssentialsCallbacks.shared.complete(token, status)
    }
}

// Completes with the state after the answer, or at once when watchOS doesn't ask any more.
@_cdecl("watchious_permission_request")
public func watchiousPermissionRequest(_ permission: Int32, _ withCriticalAlerts: Int32, _ token: Int64) {
    let permission = WatchiousPermission(rawValue: permission)
    let answer: Answer = { status in
        WatchiousEssentialsCallbacks.shared.complete(token, status)
    }
    readStatus(of: permission) { status in
        guard status != notDeclared else {
            answer(status)
            return
        }
        DispatchQueue.main.async {
            ask(for: permission, withCriticalAlerts: withCriticalAlerts != 0) {
                readStatus(of: permission, answer)
            }
        }
    }
}

private func readStatus(of permission: WatchiousPermission?, _ answer: @escaping Answer) {
    switch permission {
    case .locationWhenInUse:
        readLocationStatus(answer)
    case .locationAlways:
        #if WATCHIOUS_LOCATION_ALWAYS
        readLocationStatus(answer)
        #else
        answer(notDeclared)
        #endif
    case .notifications:
        UNUserNotificationCenter.current().getNotificationSettings { settings in
            answer(Int32(settings.authorizationStatus.rawValue))
        }
    case .microphone:
        answer(microphoneStatus())
    case .bluetooth:
        #if WATCHIOUS_BLUETOOTH
        answer(Int32(CBManager.authorization.rawValue))
        #else
        answer(notDeclared)
        #endif
    case .motion:
        answer(WatchiousSensors.shared.pedometerAuthorization())
    case nil:
        answer(notDeclared)
    }
}

// On the main thread. The completion comes on any.
private func ask(for permission: WatchiousPermission?, withCriticalAlerts: Bool, _ completion: @escaping @Sendable () -> Void) {
    switch permission {
    case .locationWhenInUse:
        #if WATCHIOUS_LOCATION
        WatchiousLocation.shared.requestAuthorization(completion)
        #endif
    case .locationAlways:
        #if WATCHIOUS_LOCATION_ALWAYS
        WatchiousLocation.shared.requestAlwaysAuthorization(completion)
        #endif
    case .notifications:
        let options: UNAuthorizationOptions = withCriticalAlerts ? [.alert, .sound, .criticalAlert] : [.alert, .sound]
        UNUserNotificationCenter.current().requestAuthorization(options: options) { _, _ in completion() }
    case .microphone:
        #if WATCHIOUS_MICROPHONE
        AVAudioApplication.requestRecordPermission { _ in completion() }
        #endif
    case .bluetooth:
        #if WATCHIOUS_BLUETOOTH
        WatchiousBluetoothQuestion.shared.ask(completion)
        #endif
    case .motion:
        WatchiousSensors.shared.requestPedometerAccess(completion)
    case nil:
        break
    }
}

private func readLocationStatus(_ answer: @escaping Answer) {
    #if WATCHIOUS_LOCATION
    DispatchQueue.main.async {
        let status = WatchiousLocation.shared.permissionStatus
        // It can block, so not on the main thread, as Apple says.
        DispatchQueue.global().async {
            answer(CLLocationManager.locationServicesEnabled() ? status : status | 0x100)
        }
    }
    #else
    answer(notDeclared)
    #endif
}

// Numbered as Core Motion's and Core Bluetooth's.
private func microphoneStatus() -> Int32 {
    #if WATCHIOUS_MICROPHONE
    switch AVAudioApplication.shared.recordPermission {
    case .granted:
        return 3
    case .denied:
        return 2
    default:
        return 0
    }
    #else
    return notDeclared
    #endif
}

#if WATCHIOUS_LOCATION_ALWAYS
// Waits for the user's answer to a question whose refusal no delegate is told of: while watchOS shows a question, the app isn't
// active. When it doesn't ask any more, the app stays active.
@MainActor
final class WatchiousQuestion {
    private static let longestWaitForQuestion: TimeInterval = 2

    private var observers: [NSObjectProtocol] = []
    private var isShown = false
    private var completion: (@Sendable () -> Void)?

    static func wait(_ completion: @escaping @Sendable () -> Void) {
        _ = WatchiousQuestion(completion)
    }

    private init(_ completion: @escaping @Sendable () -> Void) {
        self.completion = completion
        observe(WKApplication.willResignActiveNotification) { $0.isShown = true }
        observe(WKApplication.didBecomeActiveNotification) { question in
            if question.isShown {
                question.finish()
            }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + Self.longestWaitForQuestion) {
            // The app may not have been active in between when another question came right before.
            if WKApplication.shared().applicationState == .active {
                self.finish()
            } else {
                self.isShown = true
            }
        }
    }

    private func observe(_ name: Notification.Name, _ action: @escaping @MainActor (WatchiousQuestion) -> Void) {
        observers.append(NotificationCenter.default.addObserver(forName: name, object: nil, queue: .main) { _ in
            MainActor.assumeIsolated {
                action(self)
            }
        })
    }

    private func finish() {
        observers.forEach(NotificationCenter.default.removeObserver)
        observers.removeAll()
        completion?()
        completion = nil
    }
}
#endif

#if WATCHIOUS_BLUETOOTH
// watchOS asks when an app creates its first Bluetooth manager, and then tells that manager.
private final class WatchiousBluetoothQuestion: NSObject, CBCentralManagerDelegate, @unchecked Sendable {
    static let shared = WatchiousBluetoothQuestion()

    private var manager: CBCentralManager?
    private var completions: [@Sendable () -> Void] = []

    func ask(_ completion: @escaping @Sendable () -> Void) {
        guard CBManager.authorization == .notDetermined else {
            completion()
            return
        }
        completions.append(completion)
        if manager == nil {
            manager = CBCentralManager(delegate: self, queue: nil, options: [CBCentralManagerOptionShowPowerAlertKey: false])
        }
    }

    func centralManagerDidUpdateState(_ central: CBCentralManager) {
        guard CBManager.authorization != .notDetermined else {
            return
        }
        let completions = self.completions
        self.completions.removeAll()
        manager = nil
        for completion in completions {
            completion()
        }
    }
}
#endif
