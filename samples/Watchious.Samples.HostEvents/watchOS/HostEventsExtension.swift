import Foundation
import os
import UserNotifications
import WatchKit

final class HostEventsExtension: WatchiousHostExtension {
    private let logger = Logger(subsystem: Bundle.main.bundleIdentifier ?? "Watchious", category: "HostEvents")

    let userActivityTypes = [NSUserActivityTypeBrowsingWeb]

    func didFinishLaunching() {
        logger.notice("didFinishLaunching")
    }

    func didReceive(_ response: UNNotificationResponse) async -> Bool {
        logger.notice("didReceive: \(response.notification.request.identifier, privacy: .public), \(response.actionIdentifier, privacy: .public)")
        return false
    }

    func open(_ url: URL) -> Bool {
        logger.notice("open: \(url.absoluteString, privacy: .public)")
        return false
    }

    func continueActivity(_ userActivity: NSUserActivity) -> Bool {
        logger.notice("continueActivity: \(userActivity.activityType, privacy: .public)")
        return false
    }

    func handleActiveWorkoutRecovery() {
        logger.notice("handleActiveWorkoutRecovery")
    }

    func handle(_ session: WKExtendedRuntimeSession) -> Bool {
        logger.notice("handle: an extended runtime session")
        return false
    }
}
