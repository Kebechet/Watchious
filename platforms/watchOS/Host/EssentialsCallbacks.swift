import Foundation

// The C# callbacks of Watchious.Hosts.watchOS's watch APIs (Essentials/WatchOSNative.cs), registered once before the
// app starts. A completion carries the token C# passed to the call it finishes and a result.
public typealias WatchiousEssentialsCompletionCallback = @convention(c) (Int64, Int32) -> Void
public typealias WatchiousEssentialsStateCallback = @convention(c) (Int32) -> Void
public typealias WatchiousSignalCallback = @convention(c) () -> Void
public typealias WatchiousLocationCallback = @convention(c) (Int64, UnsafePointer<Double>) -> Void
public typealias WatchiousSensorCallback = @convention(c) (Int32, UnsafePointer<Double>, Int32) -> Void
public typealias WatchiousNotificationResponseCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void
public typealias WatchiousNotificationViewCallback = @convention(c) (Int64, UnsafePointer<CChar>?) -> Void
public typealias WatchiousBackgroundRefreshCallback = @convention(c) (Int64) -> Void
public typealias WatchiousTransferFinishedCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void
public typealias WatchiousSessionCallback = @convention(c) (Int32, Int32) -> Void

final class WatchiousEssentialsCallbacks: @unchecked Sendable {
    static let shared = WatchiousEssentialsCallbacks()

    var completion: WatchiousEssentialsCompletionCallback?
    var appState: WatchiousEssentialsStateCallback?
    var ambient: WatchiousEssentialsStateCallback?
    var ambientTick: WatchiousSignalCallback?
    var accessibilitySettings: WatchiousSignalCallback?
    var deviceState: WatchiousEssentialsStateCallback?
    var location: WatchiousLocationCallback?
    var locationFailed: WatchiousEssentialsCompletionCallback?
    var sensor: WatchiousSensorCallback?
    var notificationResponse: WatchiousNotificationResponseCallback?
    var notificationView: WatchiousNotificationViewCallback?
    var backgroundRefresh: WatchiousBackgroundRefreshCallback?
    var transferFinished: WatchiousTransferFinishedCallback?
    var session: WatchiousSessionCallback?

    func complete(_ token: Int64, _ result: Int32) {
        completion?(token, result)
    }
}

@_cdecl("watchious_essentials_set_callbacks")
public func watchiousEssentialsSetCallbacks(
    _ completion: WatchiousEssentialsCompletionCallback,
    _ appState: WatchiousEssentialsStateCallback,
    _ ambient: WatchiousEssentialsStateCallback,
    _ ambientTick: WatchiousSignalCallback,
    _ accessibilitySettings: WatchiousSignalCallback,
    _ deviceState: WatchiousEssentialsStateCallback,
    _ location: WatchiousLocationCallback,
    _ locationFailed: WatchiousEssentialsCompletionCallback,
    _ sensor: WatchiousSensorCallback,
    _ notificationResponse: WatchiousNotificationResponseCallback,
    _ notificationView: WatchiousNotificationViewCallback,
    _ backgroundRefresh: WatchiousBackgroundRefreshCallback,
    _ transferFinished: WatchiousTransferFinishedCallback,
    _ session: WatchiousSessionCallback
) {
    let callbacks = WatchiousEssentialsCallbacks.shared
    callbacks.completion = completion
    callbacks.appState = appState
    callbacks.ambient = ambient
    callbacks.ambientTick = ambientTick
    callbacks.accessibilitySettings = accessibilitySettings
    callbacks.deviceState = deviceState
    callbacks.location = location
    callbacks.locationFailed = locationFailed
    callbacks.sensor = sensor
    callbacks.notificationResponse = notificationResponse
    callbacks.notificationView = notificationView
    callbacks.backgroundRefresh = backgroundRefresh
    callbacks.transferFinished = transferFinished
    callbacks.session = session
}

// Runs on the main thread and waits for it, for state that belongs to the main thread.
func onMainThreadSync<T>(_ body: () -> T) -> T {
    Thread.isMainThread ? body() : DispatchQueue.main.sync(execute: body)
}
