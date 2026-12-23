import Foundation
import SwiftUI
import WatchKit
import os

// Behind IBackgroundTransfers. watchOS runs and keeps the transfers in a process of its own, also while the app is closed, and
// gives them back to a session with the same identifier. Each URLSessionTask carries its BackgroundTransfer in taskDescription.
final class WatchiousBackgroundTransfers: NSObject, URLSessionDownloadDelegate, @unchecked Sendable {
    static let shared = WatchiousBackgroundTransfers()
    static let identifier = "watchious.transfers"

    // An app that never had a transfer doesn't need the session.
    static let isUsedKey = "watchious_background_transfers"

    static let session: URLSession = {
        let configuration = URLSessionConfiguration.background(withIdentifier: identifier)
        configuration.sessionSendsLaunchEvents = true
        return URLSession(configuration: configuration, delegate: shared, delegateQueue: nil)
    }()

    struct Transfer: Codable {
        let id: String
        let uri: String
        var filePath: String
        let isUpload: Bool
    }

    struct Request: Decodable {
        let transfer: Transfer
        let method: String
        let headers: [String: String]
        let requiresUnmeteredNetwork: Bool
    }

    private struct Result: Encodable {
        let transfer: Transfer
        let statusCode: Int?
        let error: String?
    }

    private struct State {
        var fileErrors: [Int: String] = [:]
        var handlers: [Task<Void, Never>] = []
        var waiter: CheckedContinuation<Void, Never>?
        var finishedEventsAt: Date?
    }

    private let state = OSAllocatedUnfairLock(initialState: State())

    // watchOS woke the app because transfers have ended. Returns when C# has handled them.
    func run() async {
        _ = Self.session
        await withTaskCancellationHandler {
            await withCheckedContinuation { continuation in
                let isFinished = state.withLock { state in
                    // The events may have come before this call.
                    let isFinished = Task.isCancelled || state.finishedEventsAt.map { Date().timeIntervalSince($0) < 10 } ?? false
                    state.finishedEventsAt = nil
                    if !isFinished {
                        state.waiter = continuation
                    }
                    return isFinished
                }
                if isFinished {
                    continuation.resume()
                }
            }
            let handlers = state.withLock { state in
                defer { state.handlers = [] }
                return state.handlers
            }
            for handler in handlers {
                await handler.value
            }
        } onCancel: {
            expire()
        }
    }

    // The time is up.
    func expire() {
        finishEvents()
        WatchiousEssentialsCallbacks.shared.transferFinished?(0, "")
    }

    func urlSessionDidFinishEvents(forBackgroundURLSession session: URLSession) {
        finishEvents()
    }

    // The file is gone when this returns.
    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask, didFinishDownloadingTo location: URL) {
        guard let transfer = Self.transfer(of: downloadTask),
              let response = downloadTask.response as? HTTPURLResponse, (200...299).contains(response.statusCode) else {
            return
        }
        do {
            let destination = URL(fileURLWithPath: transfer.filePath)
            try FileManager.default.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
            if FileManager.default.fileExists(atPath: destination.path) {
                _ = try FileManager.default.replaceItemAt(destination, withItemAt: location)
            } else {
                try FileManager.default.moveItem(at: location, to: destination)
            }
        } catch {
            state.withLock { $0.fileErrors[downloadTask.taskIdentifier] = error.localizedDescription }
        }
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: (any Error)?) {
        let fileError = state.withLock { $0.fileErrors.removeValue(forKey: task.taskIdentifier) }
        // One that watchOS or the user cancelled has a reason, and C# has to hear of it.
        let urlError = error as? URLError
        let isCancelledByApp = urlError?.code == .cancelled && urlError?.backgroundTaskCancelledReason == nil
        guard !isCancelledByApp,
              let transfer = Self.transfer(of: task),
              let callback = WatchiousEssentialsCallbacks.shared.transferFinished else {
            return
        }
        let result = Result(
            transfer: transfer,
            statusCode: (task.response as? HTTPURLResponse)?.statusCode,
            error: error?.localizedDescription ?? fileError
        )
        guard let json = try? JSONEncoder().encode(result) else {
            return
        }
        let handler = Task { @MainActor in
            await WatchiousPendingWork.shared.run { callback($0, String(decoding: json, as: UTF8.self)) }
        }
        state.withLock { $0.handlers.append(handler) }
    }

    private func finishEvents() {
        let waiter = state.withLock { state in
            let waiter = state.waiter
            state.waiter = nil
            state.finishedEventsAt = waiter == nil ? Date() : nil
            return waiter
        }
        waiter?.resume()
    }

    // The app's folder moves when the app is updated, so a path in it is kept without it.
    static func description(of transfer: Transfer) -> String? {
        var transfer = transfer
        let home = NSHomeDirectory()
        if transfer.filePath.hasPrefix(home) {
            transfer.filePath = "~" + transfer.filePath.dropFirst(home.count)
        }
        return (try? JSONEncoder().encode(transfer)).map { String(decoding: $0, as: UTF8.self) }
    }

    static func transfer(of task: URLSessionTask) -> Transfer? {
        guard let description = task.taskDescription,
              var transfer = try? JSONDecoder().decode(Transfer.self, from: Data(description.utf8)) else {
            return nil
        }
        if transfer.filePath.hasPrefix("~") {
            transfer.filePath = NSHomeDirectory() + transfer.filePath.dropFirst()
        }
        return transfer
    }
}

extension Scene {
    // With WatchiousBackgroundTaskExtension, every background task goes to the app delegate instead.
    func watchiousBackgroundTransfers() -> some Scene {
        #if WATCHIOUS_BACKGROUND_TASKS
        self
        #else
        backgroundTask(.urlSession(WatchiousBackgroundTransfers.identifier)) {
            await WatchiousBackgroundTransfers.shared.run()
        }
        #endif
    }
}

// The transfers that ended while the app wasn't running come once it has its session again.
@_cdecl("watchious_transfers_start")
public func watchiousTransfersStart() {
    if UserDefaults.standard.bool(forKey: WatchiousBackgroundTransfers.isUsedKey) {
        _ = WatchiousBackgroundTransfers.session
    }
}

@_cdecl("watchious_transfers_enqueue")
public func watchiousTransfersEnqueue(_ json: UnsafePointer<CChar>) {
    guard let request = try? JSONDecoder().decode(WatchiousBackgroundTransfers.Request.self, from: Data(String(cString: json).utf8)),
          let url = URL(string: request.transfer.uri) else {
        hostLog.error("Background transfer: unreadable request")
        return
    }
    UserDefaults.standard.set(true, forKey: WatchiousBackgroundTransfers.isUsedKey)
    var urlRequest = URLRequest(url: url)
    urlRequest.httpMethod = request.method
    for (name, value) in request.headers {
        urlRequest.setValue(value, forHTTPHeaderField: name)
    }
    if request.requiresUnmeteredNetwork {
        urlRequest.allowsCellularAccess = false
        urlRequest.allowsExpensiveNetworkAccess = false
    }
    let session = WatchiousBackgroundTransfers.session
    let task = request.transfer.isUpload
        ? session.uploadTask(with: urlRequest, fromFile: URL(fileURLWithPath: request.transfer.filePath))
        : session.downloadTask(with: urlRequest)
    task.taskDescription = WatchiousBackgroundTransfers.description(of: request.transfer)
    task.resume()
}

// A JSON array of BackgroundTransfer. Blocks until watchOS answers, on a thread of its own, so it must not be called on the main
// thread.
@_cdecl("watchious_transfers_pending")
public func watchiousTransfersPending() -> UnsafeMutablePointer<CChar>? {
    guard UserDefaults.standard.bool(forKey: WatchiousBackgroundTransfers.isUsedKey) else {
        return nil
    }
    let isAnswered = DispatchSemaphore(value: 0)
    nonisolated(unsafe) var transfers: [WatchiousBackgroundTransfers.Transfer] = []
    WatchiousBackgroundTransfers.session.getAllTasks { tasks in
        transfers = tasks.filter { $0.state != .completed && $0.state != .canceling }.compactMap(WatchiousBackgroundTransfers.transfer)
        isAnswered.signal()
    }
    isAnswered.wait()
    return (try? JSONEncoder().encode(transfers)).flatMap { strdup(String(decoding: $0, as: UTF8.self)) }
}

@_cdecl("watchious_transfers_cancel")
public func watchiousTransfersCancel(_ id: UnsafePointer<CChar>) {
    let id = String(cString: id)
    guard UserDefaults.standard.bool(forKey: WatchiousBackgroundTransfers.isUsedKey) else {
        return
    }
    WatchiousBackgroundTransfers.session.getAllTasks { tasks in
        for task in tasks where WatchiousBackgroundTransfers.transfer(of: task)?.id == id {
            task.cancel()
        }
    }
}
