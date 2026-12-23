import Foundation
import os
import UserNotifications
import WatchKit

// Apple's push service for Watchious.Push (watchOS/ApplePushNotifications.cs).

public typealias WatchiousPushTokenCallback = @convention(c) (UnsafePointer<CChar>?, UnsafePointer<CChar>?) -> Void
public typealias WatchiousPushReceivedCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void

@MainActor
final class WatchiousPushExtension: WatchiousRemoteNotificationExtension {
    // C# sets them as the app starts, before anything can come.
    nonisolated(unsafe) fileprivate static var onToken: WatchiousPushTokenCallback?
    nonisolated(unsafe) fileprivate static var onReceived: WatchiousPushReceivedCallback?

    // The names of PushMessage in C#.
    private struct Message: Encodable {
        let title: String?
        let body: String?
        let data: [String: String]
    }

    func didFinishLaunching() {
        let modes = Bundle.main.object(forInfoDictionaryKey: "UIBackgroundModes") as? [String] ?? []
        if !modes.contains("remote-notification") {
            hostLog.warning("Push: without remote-notification in the UIBackgroundModes of Info.plist, no push with only data arrives.")
        }
    }

    func didRegisterForRemoteNotifications(deviceToken: Data) {
        Self.onToken?(deviceToken.map { String(format: "%02x", $0) }.joined(), nil)
    }

    func didFailToRegisterForRemoteNotifications(error: any Error) {
        Self.onToken?(nil, error.localizedDescription)
    }

    // watchOS calls this for a push with content-available.
    func didReceiveRemoteNotification(_ userInfo: [AnyHashable: Any]) async -> WKBackgroundFetchResult {
        await deliver(userInfo)
        return .newData
    }

    // An alert while the app is on the screen. One with content-available comes to didReceiveRemoteNotification too.
    func willPresent(_ notification: UNNotification) {
        let userInfo = notification.request.content.userInfo
        let aps = userInfo["aps"] as? [String: Any]
        guard notification.request.trigger is UNPushNotificationTrigger, aps?["content-available"] == nil else {
            return
        }
        Task {
            await deliver(userInfo)
        }
    }

    private func deliver(_ userInfo: [AnyHashable: Any]) async {
        let alert = (userInfo["aps"] as? [String: Any])?["alert"]
        let message = Message(
            title: (alert as? [String: Any])?["title"] as? String,
            body: (alert as? [String: Any])?["body"] as? String ?? alert as? String,
            data: WatchiousNotifications.texts(of: userInfo)
        )
        guard let callback = Self.onReceived, let json = try? JSONEncoder().encode(message) else {
            return
        }
        await WatchiousPendingWork.shared.run { callback($0, String(decoding: json, as: UTF8.self)) }
    }
}

@_cdecl("watchious_push_set_callbacks")
public func watchiousPushSetCallbacks(_ onToken: WatchiousPushTokenCallback, _ onReceived: WatchiousPushReceivedCallback) {
    WatchiousPushExtension.onToken = onToken
    WatchiousPushExtension.onReceived = onReceived
}

@_cdecl("watchious_push_register")
public func watchiousPushRegister() {
    Task { @MainActor in
        WKApplication.shared().registerForRemoteNotifications()
    }
}

@_cdecl("watchious_push_unregister")
public func watchiousPushUnregister() {
    Task { @MainActor in
        WKApplication.shared().unregisterForRemoteNotifications()
    }
}
