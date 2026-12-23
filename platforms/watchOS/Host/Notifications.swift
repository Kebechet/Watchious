import Foundation
import os
import UserNotifications

// UNUserNotificationCenter behind ILocalNotifications. As its delegate, it shows a notification also while the app is
// open, which watchOS otherwise keeps to the notification list. The host attaches it as it starts, since Apple asks for
// the delegate before launch finishes: a notification scheduled in an earlier run then also shows while the app is open.
final class WatchiousNotifications: NSObject, UNUserNotificationCenterDelegate, @unchecked Sendable {
    static let shared = WatchiousNotifications()

    // The route of the page that a tap opens, in the notification's userInfo. A server's push can carry it too.
    static let routeKey = "watchious_route"

    let center = UNUserNotificationCenter.current()

    func attach() {
        center.delegate = self
    }

    func userNotificationCenter(
        _ center: UNUserNotificationCenter,
        willPresent notification: UNNotification,
        withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void
    ) {
        completionHandler([.banner, .list, .sound])
    }

    func userNotificationCenter(
        _ center: UNUserNotificationCenter,
        didReceive response: UNNotificationResponse,
        withCompletionHandler completionHandler: @escaping () -> Void
    ) {
        Task { @MainActor in
            for hostExtension in watchiousHostExtensions {
                if await hostExtension.didReceive(response) {
                    completionHandler()
                    return
                }
            }
            if response.actionIdentifier == UNNotificationDefaultActionIdentifier,
               let route = response.notification.request.content.userInfo[Self.routeKey] as? String {
                watchious_open_route(route)
            }
            completionHandler()
        }
    }
}

// Completes with 1 when notifications are allowed; asks the user only the first time.
@_cdecl("watchious_notifications_request_permission")
public func watchiousNotificationsRequestPermission(_ token: Int64) {
    WatchiousNotifications.shared.center.requestAuthorization(options: [.alert, .sound]) { isGranted, _ in
        WatchiousEssentialsCallbacks.shared.complete(token, isGranted ? 1 : 0)
    }
}

// A delay of 0 or less shows it now. Completes with 1 when it's added.
@_cdecl("watchious_notifications_show")
public func watchiousNotificationsShow(
    _ id: Int32,
    _ title: UnsafePointer<CChar>,
    _ body: UnsafePointer<CChar>?,
    _ route: UnsafePointer<CChar>?,
    _ delay: Double,
    _ token: Int64
) {
    let content = UNMutableNotificationContent()
    content.title = String(cString: title)
    if let body {
        content.body = String(cString: body)
    }
    if let route {
        content.userInfo[WatchiousNotifications.routeKey] = String(cString: route)
    }
    content.sound = .default
    let trigger = delay > 0 ? UNTimeIntervalNotificationTrigger(timeInterval: delay, repeats: false) : nil
    let request = UNNotificationRequest(identifier: String(id), content: content, trigger: trigger)
    WatchiousNotifications.shared.center.add(request) { error in
        if let error {
            hostLog.error("Notification \(id): \(error.localizedDescription, privacy: .public)")
        }
        WatchiousEssentialsCallbacks.shared.complete(token, error == nil ? 1 : 0)
    }
}

@_cdecl("watchious_notifications_cancel")
public func watchiousNotificationsCancel(_ id: Int32) {
    let identifiers = [String(id)]
    let center = WatchiousNotifications.shared.center
    center.removePendingNotificationRequests(withIdentifiers: identifiers)
    center.removeDeliveredNotifications(withIdentifiers: identifiers)
}

@_cdecl("watchious_notifications_cancel_all")
public func watchiousNotificationsCancelAll() {
    let center = WatchiousNotifications.shared.center
    center.removeAllPendingNotificationRequests()
    center.removeAllDeliveredNotifications()
}
