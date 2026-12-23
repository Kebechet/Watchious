import Foundation
import os
import UserNotifications

// UNUserNotificationCenter behind ILocalNotifications. As its delegate, it shows a notification also while the app is
// open, which watchOS otherwise keeps to the notification list. The host attaches it as it starts, since Apple asks for
// the delegate before launch finishes: a notification scheduled in an earlier run then also shows while the app is open,
// and an action that launches the app in the background reaches it.
final class WatchiousNotifications: NSObject, UNUserNotificationCenterDelegate, @unchecked Sendable {
    static let shared = WatchiousNotifications()

    // The route of the page that a tap opens, in the notification's userInfo. A server's push can carry it too.
    static let routeKey = "watchious_route"

    // LocalNotification.Data, in the userInfo of the app's own notifications.
    static let dataKey = "watchious_data"

    // The whole LocalNotification as JSON, which watchious_notifications_pending gives back.
    static let sourceKey = "watchious_source"

    let center = UNUserNotificationCenter.current()

    // The ids of the actions that open the app, by category.
    @MainActor private var foregroundActions: [String: Set<String>] = [:]

    func attach() {
        center.delegate = self
    }

    func userNotificationCenter(
        _ center: UNUserNotificationCenter,
        willPresent notification: UNNotification,
        withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void
    ) {
        completionHandler([.banner, .list, .sound])
        Task { @MainActor in
            for hostExtension in watchiousHostExtensions {
                hostExtension.willPresent(notification)
            }
        }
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
            await handle(
                response.notification.request,
                action: response.actionIdentifier,
                text: (response as? UNTextInputNotificationResponse)?.userText
            )
            completionHandler()
        }
    }

    @MainActor
    func handle(_ request: UNNotificationRequest, action: String, text: String?) async {
        let isTap = action == UNNotificationDefaultActionIdentifier
        let userInfo = request.content.userInfo
        if isTap || opensApp(action, inCategory: request.content.categoryIdentifier), let route = userInfo[Self.routeKey] as? String {
            watchious_open_route(route)
        }
        // A server's push has an identifier of its own, which is no number, so C# gets 0.
        let isPush = request.trigger is UNPushNotificationTrigger
        guard let id = isPush ? 0 : Int32(request.identifier), action != UNNotificationDismissActionIdentifier else {
            return
        }
        await sendToApp(NotificationResponse(
            id: id,
            actionId: isTap ? nil : action,
            text: text,
            data: isPush ? Self.texts(of: userInfo) : userInfo[Self.dataKey] as? [String: String]
        ))
    }

    // The server's own values in a push. One that isn't text is JSON.
    static func texts(of userInfo: [AnyHashable: Any]) -> [String: String] {
        var texts: [String: String] = [:]
        for case (let key as String, let value) in userInfo where key != "aps" {
            if let text = value as? String {
                texts[key] = text
            } else if let json = try? JSONSerialization.data(withJSONObject: value, options: .fragmentsAllowed) {
                texts[key] = String(decoding: json, as: UTF8.self)
            }
        }
        return texts
    }

    // Returns when the app's handlers are done.
    @MainActor
    private func sendToApp(_ response: NotificationResponse) async {
        guard let callback = WatchiousEssentialsCallbacks.shared.notificationResponse,
              let json = try? JSONEncoder().encode(response) else {
            return
        }
        await WatchiousPendingWork.shared.run { callback($0, String(decoding: json, as: UTF8.self)) }
    }

    @MainActor
    private func opensApp(_ action: String, inCategory category: String) -> Bool {
        foregroundActions[category]?.contains(action) ?? false
    }

    @MainActor
    fileprivate func setCategories(_ categories: [NotificationCategory]) {
        foregroundActions = Dictionary(uniqueKeysWithValues: categories.map { category in
            (category.id, Set(category.actions.filter(\.opensApp).map(\.id)))
        })
        center.setNotificationCategories(Set(categories.map(\.native)))
    }
}

// The JSON between Notifications.swift and WatchOSNotifications.cs.
private struct NotificationRequest: Decodable {
    let id: Int32
    let title: String
    let subtitle: String?
    let body: String?
    let route: String?
    let data: [String: String]?
    let categoryId: String?
    let group: String?
    let imagePath: String?
    let level: Int
    let isSilent: Bool
    let delay: Double
    let interval: Double?
    let weekday: Int?
    let hour: Int?
    let minute: Int?
    let second: Int?
    let source: String

    // NotificationInterruptionLevel in C#.
    var nativeLevel: UNNotificationInterruptionLevel {
        switch level {
        case 1: .passive
        case 2: .timeSensitive
        case 3: .critical
        default: .active
        }
    }

    var sound: UNNotificationSound? {
        isSilent ? nil : level == 3 ? .defaultCritical : .default
    }

    var trigger: UNNotificationTrigger? {
        if let interval {
            return UNTimeIntervalNotificationTrigger(timeInterval: interval, repeats: true)
        }
        if let hour {
            let time = DateComponents(hour: hour, minute: minute, second: second, weekday: weekday)
            return UNCalendarNotificationTrigger(dateMatching: time, repeats: true)
        }
        return delay > 0 ? UNTimeIntervalNotificationTrigger(timeInterval: delay, repeats: false) : nil
    }

    // watchOS moves the file of an attachment to its own storage, so it gets a copy.
    var attachment: UNNotificationAttachment? {
        guard let imagePath else {
            return nil
        }
        let image = URL(fileURLWithPath: imagePath)
        let copy = FileManager.default.temporaryDirectory
            .appendingPathComponent(UUID().uuidString)
            .appendingPathExtension(image.pathExtension)
        do {
            try FileManager.default.copyItem(at: image, to: copy)
            return try UNNotificationAttachment(identifier: "image", url: copy)
        } catch {
            hostLog.error("Notification \(id), its picture: \(error.localizedDescription, privacy: .public)")
            return nil
        }
    }
}

private struct NotificationResponse: Encodable {
    let id: Int32
    let actionId: String?
    let text: String?
    let data: [String: String]?
}

private struct NotificationCategory: Decodable {
    struct Action: Decodable {
        struct TextInput: Decodable {
            let placeholder: String?
        }

        let id: String
        let title: String
        let opensApp: Bool
        let isDestructive: Bool
        let textInput: TextInput?

        var native: UNNotificationAction {
            var options: UNNotificationActionOptions = []
            if opensApp {
                options.insert(.foreground)
            }
            if isDestructive {
                options.insert(.destructive)
            }
            guard let textInput else {
                return UNNotificationAction(identifier: id, title: title, options: options)
            }
            return UNTextInputNotificationAction(
                identifier: id,
                title: title,
                options: options,
                textInputButtonTitle: title,
                textInputPlaceholder: textInput.placeholder ?? ""
            )
        }
    }

    let id: String
    let actions: [Action]

    var native: UNNotificationCategory {
        UNNotificationCategory(identifier: id, actions: actions.map(\.native), intentIdentifiers: [], options: [])
    }
}

private func decode<T: Decodable>(_ json: UnsafePointer<CChar>) -> T? {
    do {
        return try JSONDecoder().decode(T.self, from: Data(String(cString: json).utf8))
    } catch {
        hostLog.error("Notifications: \(String(describing: error), privacy: .public)")
        return nil
    }
}

// Completes with 1 when notifications are allowed; asks the user only the first time.
@_cdecl("watchious_notifications_request_permission")
public func watchiousNotificationsRequestPermission(_ withCriticalAlerts: Int32, _ token: Int64) {
    let options: UNAuthorizationOptions = withCriticalAlerts != 0 ? [.alert, .sound, .criticalAlert] : [.alert, .sound]
    WatchiousNotifications.shared.center.requestAuthorization(options: options) { isGranted, _ in
        WatchiousEssentialsCallbacks.shared.complete(token, isGranted ? 1 : 0)
    }
}

@_cdecl("watchious_notifications_set_categories")
public func watchiousNotificationsSetCategories(_ json: UnsafePointer<CChar>) {
    if let categories: [NotificationCategory] = decode(json) {
        onMainThreadSync {
            MainActor.assumeIsolated {
                WatchiousNotifications.shared.setCategories(categories)
            }
        }
    }
}

// Completes with 1 when it's added.
@_cdecl("watchious_notifications_show")
public func watchiousNotificationsShow(_ json: UnsafePointer<CChar>, _ token: Int64) {
    guard let notification: NotificationRequest = decode(json) else {
        WatchiousEssentialsCallbacks.shared.complete(token, 0)
        return
    }
    let content = UNMutableNotificationContent()
    content.title = notification.title
    content.subtitle = notification.subtitle ?? ""
    content.body = notification.body ?? ""
    content.categoryIdentifier = notification.categoryId ?? ""
    content.threadIdentifier = notification.group ?? ""
    content.interruptionLevel = notification.nativeLevel
    content.sound = notification.sound
    content.attachments = notification.attachment.map { [$0] } ?? []
    content.userInfo[WatchiousNotifications.sourceKey] = notification.source
    if let route = notification.route {
        content.userInfo[WatchiousNotifications.routeKey] = route
    }
    if let data = notification.data {
        content.userInfo[WatchiousNotifications.dataKey] = data
    }
    let request = UNNotificationRequest(identifier: String(notification.id), content: content, trigger: notification.trigger)
    WatchiousNotifications.shared.center.add(request) { error in
        if let error {
            hostLog.error("Notification \(notification.id): \(error.localizedDescription, privacy: .public)")
        }
        WatchiousEssentialsCallbacks.shared.complete(token, error == nil ? 1 : 0)
    }
}

// A JSON array of the sources of the notifications that haven't come yet. Blocks until watchOS answers, on a thread of its
// own, so it must not be called on the main thread.
@_cdecl("watchious_notifications_pending")
public func watchiousNotificationsPending() -> UnsafeMutablePointer<CChar>? {
    let isAnswered = DispatchSemaphore(value: 0)
    nonisolated(unsafe) var sources: [String] = []
    WatchiousNotifications.shared.center.getPendingNotificationRequests { requests in
        sources = requests.compactMap { $0.content.userInfo[WatchiousNotifications.sourceKey] as? String }
        isAnswered.signal()
    }
    isAnswered.wait()
    return strdup("[" + sources.joined(separator: ",") + "]")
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
