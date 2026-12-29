import SwiftUI
import UserNotifications
import WatchKit
import os
#if WATCHIOUS_LIVE_ACTIVITIES
import WidgetKit
#endif

// What an optional package adds to the host to get the callbacks that watchOS gives only to the app object. The package
// names its class in the HostExtensionType of its WatchiousWatchOSHostSource item, and Watchious.Sdk generates
// watchiousHostExtensions, with one object of each. They are created before .NET starts, and called on the main thread.
// A function that returns a Bool returns true when it took what it got: the extensions after it aren't asked then.
@MainActor
protocol WatchiousHostExtension: AnyObject {
    // .NET runs by now, so C# has already given the package's Swift its callbacks if a hosted service does it.
    func didFinishLaunching()

    // A notification comes while the app is on the screen. The host shows it.
    func willPresent(_ notification: UNNotification)

    func didReceive(_ response: UNNotificationResponse) async -> Bool

    func open(_ url: URL) -> Bool

    // SwiftUI asks for the types up front: NSUserActivityTypeBrowsingWeb, or one of the app's NSUserActivityTypes.
    var userActivityTypes: [String] { get }

    func continueActivity(_ userActivity: NSUserActivity) -> Bool

    // watchOS relaunched the app, whose workout still runs (HKHealthStore.recoverActiveWorkoutSession).
    func handleActiveWorkoutRecovery()

    // A session scheduled earlier has started, and maybe launched the app. The one that takes it sets its delegate; one that
    // nobody takes belongs to IRuntimeSession.
    func handle(_ session: WKExtendedRuntimeSession) -> Bool
}

extension WatchiousHostExtension {
    var userActivityTypes: [String] { [] }

    func didFinishLaunching() {}

    func willPresent(_ notification: UNNotification) {}

    func didReceive(_ response: UNNotificationResponse) async -> Bool { false }

    func open(_ url: URL) -> Bool { false }

    func continueActivity(_ userActivity: NSUserActivity) -> Bool { false }

    func handleActiveWorkoutRecovery() {}

    func handle(_ session: WKExtendedRuntimeSession) -> Bool { false }
}

// These two exist only for a package that asks for them with HostCapabilities, because they change an app that doesn't
// use them: App Store Connect expects the push entitlement of an app with the remote notification callbacks
// (ITMS-90078), and an app with the background task callback has to complete every task itself.
#if WATCHIOUS_REMOTE_NOTIFICATIONS
@MainActor
protocol WatchiousRemoteNotificationExtension: WatchiousHostExtension {
    // After WKApplication.shared().registerForRemoteNotifications(), which the package calls.
    func didRegisterForRemoteNotifications(deviceToken: Data)

    func didFailToRegisterForRemoteNotifications(error: any Error)

    func didReceiveRemoteNotification(_ userInfo: [AnyHashable: Any]) async -> WKBackgroundFetchResult
}
#endif

#if WATCHIOUS_BACKGROUND_TASKS
@MainActor
protocol WatchiousBackgroundTaskExtension: WatchiousHostExtension {
    // The one that takes the task completes it. The host completes a task that nobody takes.
    func handle(_ task: WKRefreshBackgroundTask) -> Bool
}
#endif

final class WatchiousAppDelegate: NSObject, WKApplicationDelegate {
    func applicationDidFinishLaunching() {
        for hostExtension in watchiousHostExtensions {
            hostExtension.didFinishLaunching()
        }
    }

    func handleActiveWorkoutRecovery() {
        for hostExtension in watchiousHostExtensions {
            hostExtension.handleActiveWorkoutRecovery()
        }
    }

    func handle(_ extendedRuntimeSession: WKExtendedRuntimeSession) {
        if !watchiousHostExtensions.contains(where: { $0.handle(extendedRuntimeSession) }) {
            WatchiousRuntimeSession.shared.resume(extendedRuntimeSession)
        }
    }

    #if WATCHIOUS_REMOTE_NOTIFICATIONS
    private var remoteNotificationExtensions: [any WatchiousRemoteNotificationExtension] {
        watchiousHostExtensions.compactMap { $0 as? any WatchiousRemoteNotificationExtension }
    }

    func didRegisterForRemoteNotifications(withDeviceToken deviceToken: Data) {
        for hostExtension in remoteNotificationExtensions {
            hostExtension.didRegisterForRemoteNotifications(deviceToken: deviceToken)
        }
    }

    func didFailToRegisterForRemoteNotificationsWithError(_ error: any Error) {
        for hostExtension in remoteNotificationExtensions {
            hostExtension.didFailToRegisterForRemoteNotifications(error: error)
        }
    }

    func didReceiveRemoteNotification(
        _ userInfo: [AnyHashable: Any],
        fetchCompletionHandler completionHandler: @escaping (WKBackgroundFetchResult) -> Void
    ) {
        Task { @MainActor in
            var results: [WKBackgroundFetchResult] = []
            for hostExtension in remoteNotificationExtensions {
                results.append(await hostExtension.didReceiveRemoteNotification(userInfo))
            }
            completionHandler(results.contains(.newData) ? .newData : results.contains(.failed) ? .failed : .noData)
        }
    }
    #endif

    #if WATCHIOUS_BACKGROUND_TASKS
    func handle(_ backgroundTasks: Set<WKRefreshBackgroundTask>) {
        let hostExtensions = watchiousHostExtensions.compactMap { $0 as? any WatchiousBackgroundTaskExtension }
        for task in backgroundTasks where !hostExtensions.contains(where: { $0.handle(task) }) {
            if task is WKApplicationRefreshBackgroundTask, task.userInfo as? String == WatchiousBackgroundRefresh.identifier {
                task.expirationHandler = { WatchiousBackgroundRefresh.expire() }
                Task {
                    await WatchiousBackgroundRefresh.run()
                    task.setTaskCompletedWithSnapshot(false)
                }
            } else if let transfers = task as? WKURLSessionRefreshBackgroundTask,
                      transfers.sessionIdentifier == WatchiousBackgroundTransfers.identifier {
                task.expirationHandler = { WatchiousBackgroundTransfers.shared.expire() }
                Task {
                    await WatchiousBackgroundTransfers.shared.run()
                    task.setTaskCompletedWithSnapshot(false)
                }
            } else if let snapshot = task as? WKSnapshotRefreshBackgroundTask {
                snapshot.setTaskCompleted(restoredDefaultState: false, estimatedSnapshotExpiration: .distantFuture, userInfo: nil)
            } else {
                task.setTaskCompletedWithSnapshot(false)
            }
        }
    }
    #endif
}

// The callbacks that SwiftUI gives to views. A link that no extension takes opens the page it names.
struct WatchiousHostExtensionEvents: ViewModifier {
    #if WATCHIOUS_LIVE_ACTIVITIES
    private static let ownUserActivityTypes = [NSUserActivityTypeBrowsingWeb, NSUserActivityTypeLiveActivity]
    #else
    private static let ownUserActivityTypes = [NSUserActivityTypeBrowsingWeb]
    #endif

    private let userActivityTypes = Set(watchiousHostExtensions.flatMap(\.userActivityTypes) + ownUserActivityTypes).sorted()

    func body(content: Content) -> some View {
        content
            .onOpenURL { url in
                if !watchiousHostExtensions.contains(where: { $0.open(url) }) {
                    watchious_open_route(url.absoluteString)
                }
            }
            .background {
                ForEach(userActivityTypes, id: \.self) { type in
                    Color.clear.onContinueUserActivity(type) { userActivity in
                        let isTaken = watchiousHostExtensions.contains {
                            $0.userActivityTypes.contains(type) && $0.continueActivity(userActivity)
                        }
                        if !isTaken, let route = Self.route(of: userActivity) {
                            watchious_open_route(route)
                        }
                    }
                }
            }
    }

    // The iPhone app's Live Activity without a link of its own, which would come to onOpenURL, opens the page that the project names.
    private static func route(of userActivity: NSUserActivity) -> String? {
        #if WATCHIOUS_LIVE_ACTIVITIES
        if userActivity.activityType == NSUserActivityTypeLiveActivity {
            return Bundle.main.object(forInfoDictionaryKey: "WatchiousLiveActivityRoute") as? String
        }
        #endif
        return userActivity.webpageURL?.absoluteString
    }
}
