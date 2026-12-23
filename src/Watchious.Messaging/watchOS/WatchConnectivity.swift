import Foundation
import os
import WatchConnectivity
import WatchKit

// WatchConnectivity for Watchious.Messaging (watchOS/WatchConnectivityPhoneMessaging.cs). Dictionaries cross to C#
// as JSON objects of strings; Plugin.Maui.WearableMessaging on the iPhone reads every value as text too.

public typealias WatchiousMessageCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void
public typealias WatchiousReplyCallback = @convention(c) (Int64, UnsafePointer<CChar>?, UnsafePointer<CChar>?) -> Void
public typealias WatchiousContextCallback = @convention(c) (UnsafePointer<CChar>) -> Void
public typealias WatchiousActivatedCallback = @convention(c) (UnsafePointer<CChar>?) -> Void
public typealias WatchiousReachabilityCallback = @convention(c) (Int32) -> Void
public typealias WatchiousFileCallback = @convention(c) (Int64, UnsafePointer<CChar>, UnsafePointer<CChar>) -> Void
public typealias WatchiousFileProgressCallback = @convention(c) (Int64, Double) -> Void
public typealias WatchiousFileFinishedCallback = @convention(c) (Int64, UnsafePointer<CChar>?) -> Void

// Data that the phone sent in the background launches a closed app with a background task. The app gets time until the task is
// completed, so that comes once the session has nothing more to deliver and C# is done with what it delivered.
@MainActor
final class WatchiousMessagingExtension: WatchiousBackgroundTaskExtension {
    fileprivate static weak var current: WatchiousMessagingExtension?

    private var tasks: [WKWatchConnectivityRefreshBackgroundTask] = []
    private var observations: [NSKeyValueObservation] = []

    init() {
        Self.current = self
    }

    func handle(_ task: WKRefreshBackgroundTask) -> Bool {
        guard let task = task as? WKWatchConnectivityRefreshBackgroundTask else {
            return false
        }
        if observations.isEmpty {
            observations = [
                WCSession.default.observe(\.activationState) { _, _ in Self.completeTasksIfDone() },
                WCSession.default.observe(\.hasContentPending) { _, _ in Self.completeTasksIfDone() },
            ]
        }
        task.expirationHandler = {
            Task { @MainActor in
                Self.current?.completeTasks()
            }
        }
        tasks.append(task)
        Self.completeTasksIfDone()
        return true
    }

    nonisolated fileprivate static func completeTasksIfDone() {
        Task { @MainActor in
            let session = WCSession.default
            if session.activationState == .activated, !session.hasContentPending, !WatchiousMessagingSession.shared.isHandling {
                current?.completeTasks()
            }
        }
    }

    private func completeTasks() {
        for task in tasks {
            task.setTaskCompletedWithSnapshot(false)
        }
        tasks = []
    }
}

private final class WatchiousMessagingSession: NSObject, WCSessionDelegate, @unchecked Sendable {
    static let shared = WatchiousMessagingSession()

    var onMessage: WatchiousMessageCallback?
    var onReply: WatchiousReplyCallback?
    var onContext: WatchiousContextCallback?
    var onUserInfo: WatchiousMessageCallback?
    var onActivated: WatchiousActivatedCallback?
    var onReachability: WatchiousReachabilityCallback?
    var onFile: WatchiousFileCallback?
    var onFileProgress: WatchiousFileProgressCallback?
    var onFileFinished: WatchiousFileFinishedCallback?

    private let lock = NSLock()
    private var replyHandlers: [Int64: ([String: Any]) -> Void] = [:]
    private var lastReplyToken: Int64 = 0
    private var handlingTokens: Set<Int64> = []
    private var lastHandlingToken: Int64 = 0
    // Those that this process started.
    private var fileTransfers: [Int64: (transfer: WCSessionFileTransfer, observation: NSKeyValueObservation)] = [:]

    // A question the app doesn't answer is let go after this, unanswered, so that its handler doesn't stay for the
    // life of the app; the phone has stopped waiting by then (the plugin waits 5 s unless told otherwise), as with an
    // unanswered question on Wear OS.
    private static let replyLifetime: TimeInterval = 120

    var isReachable: Bool {
        WCSession.isSupported() && WCSession.default.activationState == .activated && WCSession.default.isReachable
    }

    // C# has a user info or a file that it isn't done with.
    var isHandling: Bool {
        lock.lock()
        defer { lock.unlock() }
        return !handlingTokens.isEmpty
    }

    func activate() {
        guard WCSession.isSupported() else {
            return
        }
        WCSession.default.delegate = self
        WCSession.default.activate()
    }

    func reply(token: Int64, message: [String: Any]) {
        lock.lock()
        let handler = replyHandlers.removeValue(forKey: token)
        lock.unlock()
        handler?(message)
    }

    private func startHandling() -> Int64 {
        lock.lock()
        defer { lock.unlock() }
        lastHandlingToken += 1
        handlingTokens.insert(lastHandlingToken)
        return lastHandlingToken
    }

    func handled(token: Int64) {
        lock.lock()
        handlingTokens.remove(token)
        lock.unlock()
        WatchiousMessagingExtension.completeTasksIfDone()
    }

    func transferFile(id: Int64, path: String, metadata: [String: Any]?) {
        let onFileProgress = onFileProgress
        // From before it starts, as it may fail at once.
        lock.lock()
        defer { lock.unlock() }
        let transfer = WCSession.default.transferFile(URL(fileURLWithPath: path), metadata: metadata)
        let observation = transfer.progress.observe(\.fractionCompleted) { progress, _ in
            onFileProgress?(id, progress.fractionCompleted)
        }
        fileTransfers[id] = (transfer, observation)
    }

    func cancelFile(id: Int64) {
        lock.lock()
        let transfer = fileTransfers.removeValue(forKey: id)?.transfer
        lock.unlock()
        transfer?.cancel()
    }

    func session(_ session: WCSession, activationDidCompleteWith activationState: WCSessionActivationState, error: Error?) {
        if activationState == .activated {
            onActivated?(nil)
        } else {
            (error?.localizedDescription ?? "the session is not active").withCString { onActivated?($0) }
        }
        if !session.receivedApplicationContext.isEmpty {
            deliverContext(session.receivedApplicationContext)
        }
    }

    func session(_ session: WCSession, didReceiveMessage message: [String: Any]) {
        deliver(message, token: 0)
    }

    // The phone waits for an answer: C# gets a token to answer with.
    func session(_ session: WCSession, didReceiveMessage message: [String: Any], replyHandler: @escaping ([String: Any]) -> Void) {
        lock.lock()
        lastReplyToken += 1
        let token = lastReplyToken
        replyHandlers[token] = replyHandler
        lock.unlock()
        DispatchQueue.global().asyncAfter(deadline: .now() + Self.replyLifetime) { [weak self] in
            guard let self else {
                return
            }
            self.lock.lock()
            self.replyHandlers.removeValue(forKey: token)
            self.lock.unlock()
        }
        deliver(message, token: token)
    }

    func session(_ session: WCSession, didReceiveApplicationContext applicationContext: [String: Any]) {
        deliverContext(applicationContext)
    }

    func session(_ session: WCSession, didReceiveUserInfo userInfo: [String: Any] = [:]) {
        guard let onUserInfo else {
            return
        }
        let token = startHandling()
        watchiousJSON(userInfo).withCString { onUserInfo(token, $0) }
    }

    func session(_ session: WCSession, didReceive file: WCSessionFile) {
        guard let onFile else {
            return
        }
        let token = startHandling()
        file.fileURL.path.withCString { path in
            watchiousJSON(file.metadata ?? [:]).withCString { onFile(token, path, $0) }
        }
    }

    func session(_ session: WCSession, didFinish fileTransfer: WCSessionFileTransfer, error: Error?) {
        lock.lock()
        let id = fileTransfers.first { $0.value.transfer === fileTransfer }?.key
        if let id {
            fileTransfers.removeValue(forKey: id)
        }
        lock.unlock()
        guard let id else {
            if let error {
                hostLog.error("A file for the phone failed: \(error.localizedDescription, privacy: .public)")
            }
            return
        }
        if let error {
            error.localizedDescription.withCString { onFileFinished?(id, $0) }
        } else {
            onFileFinished?(id, nil)
        }
    }

    func session(_ session: WCSession, didFinish userInfoTransfer: WCSessionUserInfoTransfer, error: Error?) {
        if let error {
            hostLog.error("A user info for the phone failed: \(error.localizedDescription, privacy: .public)")
        }
    }

    func sessionReachabilityDidChange(_ session: WCSession) {
        onReachability?(session.isReachable ? 1 : 0)
    }

    private func deliver(_ message: [String: Any], token: Int64) {
        guard let onMessage else {
            return
        }
        watchiousJSON(message).withCString { onMessage(token, $0) }
    }

    private func deliverContext(_ context: [String: Any]) {
        guard let onContext else {
            return
        }
        watchiousJSON(context).withCString { onContext($0) }
    }
}

private func watchiousJSON(_ dictionary: [String: Any]) -> String {
    let strings = dictionary.mapValues(watchiousText)
    guard let data = try? JSONSerialization.data(withJSONObject: strings) else {
        return "{}"
    }
    return String(decoding: data, as: UTF8.self)
}

// A value as text, the way Watchious.Messaging reads the plugin's JSON on Wear OS (MessageJson.cs): a string as it is,
// anything else as its JSON, so true arrives as "true" rather than NSNumber's "1".
private func watchiousText(_ value: Any) -> String {
    if let string = value as? String {
        return string
    }
    // JSONSerialization raises an Objective-C exception, which Swift can't catch, on a value it can't encode.
    guard JSONSerialization.isValidJSONObject([value]),
          let data = try? JSONSerialization.data(withJSONObject: value, options: .fragmentsAllowed) else {
        return "\(value)"
    }
    return String(decoding: data, as: UTF8.self)
}

private func watchiousDictionary(_ json: UnsafePointer<CChar>) -> [String: Any] {
    let data = Data(String(cString: json).utf8)
    return (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
}

@_cdecl("watchious_messaging_start")
public func watchiousMessagingStart(
    _ onActivated: WatchiousActivatedCallback,
    _ onMessage: WatchiousMessageCallback,
    _ onReply: WatchiousReplyCallback,
    _ onContext: WatchiousContextCallback,
    _ onUserInfo: WatchiousMessageCallback,
    _ onReachability: WatchiousReachabilityCallback
) {
    let session = WatchiousMessagingSession.shared
    session.onActivated = onActivated
    session.onMessage = onMessage
    session.onReply = onReply
    session.onContext = onContext
    session.onUserInfo = onUserInfo
    session.onReachability = onReachability
    session.activate()
}

@_cdecl("watchious_messaging_is_reachable")
public func watchiousMessagingIsReachable() -> Int32 {
    WatchiousMessagingSession.shared.isReachable ? 1 : 0
}

// requestId 0 sends without waiting for an answer.
@_cdecl("watchious_messaging_send")
public func watchiousMessagingSend(_ json: UnsafePointer<CChar>, _ requestId: Int64) -> Int32 {
    let session = WatchiousMessagingSession.shared
    guard session.isReachable else {
        return 1
    }
    let message = watchiousDictionary(json)
    if requestId == 0 {
        // Without a reply handler WatchConnectivity reports no delivery, only a failure, which comes after
        // SendMessageAsync has returned, so it is logged.
        WCSession.default.sendMessage(message, replyHandler: nil, errorHandler: { error in
            hostLog.error("A message to the phone failed: \(error.localizedDescription, privacy: .public)")
        })
        return 0
    }
    let onReply = session.onReply
    WCSession.default.sendMessage(
        message,
        replyHandler: { reply in
            watchiousJSON(reply).withCString { onReply?(requestId, $0, nil) }
        },
        errorHandler: { error in
            error.localizedDescription.withCString { onReply?(requestId, nil, $0) }
        })
    return 0
}

@_cdecl("watchious_messaging_reply")
public func watchiousMessagingReply(_ token: Int64, _ json: UnsafePointer<CChar>) {
    WatchiousMessagingSession.shared.reply(token: token, message: watchiousDictionary(json))
}

@_cdecl("watchious_messaging_update_context")
public func watchiousMessagingUpdateContext(_ json: UnsafePointer<CChar>) -> Int32 {
    guard WCSession.isSupported(), WCSession.default.activationState == .activated else {
        return 1
    }
    do {
        try WCSession.default.updateApplicationContext(watchiousDictionary(json))
        return 0
    } catch {
        hostLog.error("The application context for the phone failed: \(error.localizedDescription, privacy: .public)")
        return 1
    }
}

@_cdecl("watchious_messaging_is_companion_installed")
public func watchiousMessagingIsCompanionInstalled() -> Int32 {
    WCSession.default.isCompanionAppInstalled ? 1 : 0
}

@_cdecl("watchious_messaging_transfer_user_info")
public func watchiousMessagingTransferUserInfo(_ json: UnsafePointer<CChar>) {
    WCSession.default.transferUserInfo(watchiousDictionary(json))
}

@_cdecl("watchious_messaging_handled")
public func watchiousMessagingHandled(_ token: Int64) {
    WatchiousMessagingSession.shared.handled(token: token)
}

@_cdecl("watchious_messaging_set_file_callbacks")
public func watchiousMessagingSetFileCallbacks(
    _ onFile: WatchiousFileCallback,
    _ onProgress: WatchiousFileProgressCallback,
    _ onFinished: WatchiousFileFinishedCallback
) {
    let session = WatchiousMessagingSession.shared
    session.onFile = onFile
    session.onFileProgress = onProgress
    session.onFileFinished = onFinished
}

@_cdecl("watchious_messaging_transfer_file")
public func watchiousMessagingTransferFile(_ id: Int64, _ path: UnsafePointer<CChar>, _ metadata: UnsafePointer<CChar>?) {
    WatchiousMessagingSession.shared.transferFile(id: id, path: String(cString: path), metadata: metadata.map(watchiousDictionary))
}

@_cdecl("watchious_messaging_cancel_file")
public func watchiousMessagingCancelFile(_ id: Int64) {
    WatchiousMessagingSession.shared.cancelFile(id: id)
}
