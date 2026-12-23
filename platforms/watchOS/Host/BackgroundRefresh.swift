import SwiftUI
import WatchKit
import os

// Behind IBackgroundTasks. C# knows the app's tasks and when each is due (WatchOSBackgroundRefresh); here is only the one
// refresh that watchOS wakes the app for.
@MainActor
enum WatchiousBackgroundRefresh {
    // The userInfo of the app's refresh, by which SwiftUI finds its handler. Nonisolated for the scene modifier.
    nonisolated static let identifier = "watchious"

    static func run() async {
        guard let callback = WatchiousEssentialsCallbacks.shared.backgroundRefresh else {
            return
        }
        await withTaskCancellationHandler {
            await WatchiousPendingWork.shared.run { callback($0) }
        } onCancel: {
            expire()
        }
    }

    // The time is up.
    nonisolated static func expire() {
        WatchiousEssentialsCallbacks.shared.backgroundRefresh?(0)
    }
}

extension Scene {
    // With WatchiousBackgroundTaskExtension, every background task goes to the app delegate instead.
    func watchiousBackgroundRefresh() -> some Scene {
        #if WATCHIOUS_BACKGROUND_TASKS
        self
        #else
        backgroundTask(.appRefresh(WatchiousBackgroundRefresh.identifier)) {
            await WatchiousBackgroundRefresh.run()
        }
        #endif
    }
}

@_cdecl("watchious_background_request_refresh")
public func watchiousBackgroundRequestRefresh(_ delay: Double) {
    Task { @MainActor in
        WKApplication.shared().scheduleBackgroundRefresh(
            withPreferredDate: Date(timeIntervalSinceNow: delay),
            userInfo: WatchiousBackgroundRefresh.identifier as NSString
        ) { error in
            if let error {
                hostLog.error("Background refresh: \(error.localizedDescription, privacy: .public)")
            }
        }
    }
}
