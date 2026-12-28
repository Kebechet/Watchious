import Foundation
import SwiftUI
import UserNotifications
import WatchConnectivity

// What the simulator can't do, given to the host as watchOS would (Watch.cs, FakePhone.cs).

// Only a tap could answer the question that the host's request shows. A provisional one is granted without a question.
@_cdecl("watchious_tests_allow_notifications")
public func watchiousTestsAllowNotifications() {
    _ = provisionalRequests
}

private let provisionalRequests: Void = {
    let center = UNUserNotificationCenter.self
    method_exchangeImplementations(
        class_getInstanceMethod(center, #selector(UNUserNotificationCenter.requestAuthorization(options:completionHandler:)))!,
        class_getInstanceMethod(center, #selector(UNUserNotificationCenter.requestProvisionalAuthorization(options:completionHandler:)))!)
}()

extension UNUserNotificationCenter {
    // Once they are exchanged, its own name calls the original.
    @objc fileprivate func requestProvisionalAuthorization(options: UNAuthorizationOptions, completionHandler: @escaping @Sendable (Bool, Error?) -> Void) {
        requestProvisionalAuthorization(options: options.union(.provisional)) { isGranted, error in
            guard isGranted else {
                completionHandler(false, error)
                return
            }
            UNUserNotificationCenter.current().waitUntilItTakesNotifications(attempts: 100) {
                completionHandler(true, error)
            }
        }
    }

    // On a slow simulator the notification service still refuses notifications for a moment after it has allowed them
    // (https://github.com/Kebechet/Watchious/issues/247).
    private func waitUntilItTakesNotifications(attempts: Int, then complete: @escaping @Sendable () -> Void) {
        let identifier = "watchious-tests-is-allowed"
        let tomorrow = UNTimeIntervalNotificationTrigger(timeInterval: 24 * 60 * 60, repeats: false)
        add(UNNotificationRequest(identifier: identifier, content: UNNotificationContent(), trigger: tomorrow)) { error in
            let center = UNUserNotificationCenter.current()
            if error != nil && attempts > 1 {
                DispatchQueue.global().asyncAfter(deadline: .now() + 0.1) {
                    center.waitUntilItTakesNotifications(attempts: attempts - 1, then: complete)
                }
                return
            }
            center.removePendingNotificationRequests(withIdentifiers: [identifier])
            complete()
        }
    }
}

// The titles, one per line.
@_cdecl("watchious_tests_shown_notifications")
public func watchiousTestsShownNotifications() -> UnsafeMutablePointer<CChar>? {
    let answered = DispatchSemaphore(value: 0)
    let titles = Titles()
    UNUserNotificationCenter.current().getDeliveredNotifications { notifications in
        titles.text = notifications.map(\.request.content.title).joined(separator: "\n")
        answered.signal()
    }
    answered.wait()
    return strdup(titles.text)
}

private final class Titles: @unchecked Sendable {
    var text = ""
}

@_cdecl("watchious_tests_set_app_state")
public func watchiousTestsSetAppState(_ state: Int32) {
    WatchiousAppState.shared.update(phase: state == 0 ? .active : state == 1 ? .inactive : .background)
}

@_cdecl("watchious_tests_set_dimmed")
public func watchiousTestsSetDimmed(_ isDimmed: Int32) {
    WatchiousAppState.shared.update(isLuminanceReduced: isDimmed != 0)
}

private let accelerometer: Int32 = 0
private let deviceMotion: Int32 = 8

@_cdecl("watchious_tests_simulate_motion")
public func watchiousTestsSimulateMotion(_ isOn: Int32) {
    #if targetEnvironment(simulator)
    WatchiousSensors.shared.simulated = isOn != 0 ? [accelerometer, deviceMotion] : []
    #endif
}

// Of a watch that nobody moves.
@_cdecl("watchious_tests_report_motion")
public func watchiousTestsReportMotion(_ x: Double, _ y: Double, _ z: Double) {
    #if targetEnvironment(simulator)
    reportSensor(accelerometer, x, y, z)
    reportSensor(deviceMotion, x, y, z, 0, 0, 0)
    #endif
}

private final class Answer: @unchecked Sendable {
    static let shared = Answer()

    private let lock = NSLock()
    private var json: String?

    func set(_ answer: [String: Any]) {
        let data = try? JSONSerialization.data(withJSONObject: answer)
        lock.withLock { json = data.map { String(decoding: $0, as: UTF8.self) } }
    }

    func get() -> String? {
        lock.withLock { json }
    }
}

private func dictionary(_ json: UnsafePointer<CChar>) -> [String: Any] {
    (try? JSONSerialization.jsonObject(with: Data(String(cString: json).utf8))) as? [String: Any] ?? [:]
}

@_cdecl("watchious_tests_phone_message")
public func watchiousTestsPhoneMessage(_ json: UnsafePointer<CChar>) {
    WCSession.default.delegate?.session?(WCSession.default, didReceiveMessage: dictionary(json))
}

@_cdecl("watchious_tests_phone_ask")
public func watchiousTestsPhoneAsk(_ json: UnsafePointer<CChar>) {
    WCSession.default.delegate?.session?(WCSession.default, didReceiveMessage: dictionary(json)) { Answer.shared.set($0) }
}

@_cdecl("watchious_tests_phone_answer")
public func watchiousTestsPhoneAnswer() -> UnsafeMutablePointer<CChar>? {
    Answer.shared.get().map { strdup($0) }
}

@_cdecl("watchious_tests_phone_context")
public func watchiousTestsPhoneContext(_ json: UnsafePointer<CChar>) {
    WCSession.default.delegate?.session?(WCSession.default, didReceiveApplicationContext: dictionary(json))
}

@_cdecl("watchious_tests_phone_user_info")
public func watchiousTestsPhoneUserInfo(_ json: UnsafePointer<CChar>) {
    WCSession.default.delegate?.session?(WCSession.default, didReceiveUserInfo: dictionary(json))
}
