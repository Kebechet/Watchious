import Foundation
import os
import WatchKit

// The packages' Swift belongs to the app's C#, which runs on the computer. Only its native views are here.
@MainActor let watchiousHostExtensions: [any WatchiousHostExtension] = []

// Live mode's host on watchOS: the SwiftUI host built without .NET, from the sources Kebechet.Watchious.Sdk ships
// (dotnet build -t:WatchiousLive, which runs its tools/build-live-watch-app.sh). The app's C# runs on a computer
// (dotnet run -f net10.0 -- --live), and these stand in for the four functions .NET exports to the host (Watchious.h):
// the computer sends the app's patches, and the taps and confirmations go back, over plain HTTP (Watchious.Preview's
// WatchiousLive.cs). The computer is the launch argument --watchious-live=http://<computer>:5293/<token>.
final class WatchiousLiveConnection: @unchecked Sendable {
    static let shared = WatchiousLiveConnection()

    private static let patchBatch: UInt8 = 1
    private static let json: UInt8 = 2
    private static let headerBytes = 1 + 8 + 4
    // As often as WatchOSBattery in C#, since watchOS tells no change of the battery.
    private static let batteryInterval: TimeInterval = 10

    private let baseURL: URL
    private let urlSession: URLSession
    // Events and confirmations reach the computer in their order.
    private let sendQueue = DispatchQueue(label: "watchious.live.send")
    private let lock = NSLock()
    private var sessionId: String?
    private var applyPatches: watchious_patches_callback?
    private var reportError: watchious_text_callback?
    private var hasShownPatches = false
    // What the app must get even when no session runs as it comes: the page to open, or what the user did with a notification that opened
    // the live host.
    private var undelivered: [(message: [String: Any], completion: () -> Void)] = []
    // The last message of the session this host got, which the next request confirms. Read on the polling thread only.
    private var lastSequence: Int64 = 0
    // What the computer knows of the watch. On the sendQueue only.
    private var sentSettings: [String: String] = [:]
    private var batteryTimer: DispatchSourceTimer?
    // Not yet sent, by the sensor's name.
    private var readings: [String: [Double]] = [:]

    init() {
        let prefix = "--watchious-live="
        let argument = ProcessInfo.processInfo.arguments.first { $0.hasPrefix(prefix) }
        // Opened on the watch, by its icon or a notification, it goes on with the computer that it was last started with.
        let computer = "watchious_live"
        if let argument {
            UserDefaults.standard.set(String(argument.dropFirst(prefix.count)), forKey: computer)
        }
        let text = UserDefaults.standard.string(forKey: computer) ?? "http://localhost:5293"
        baseURL = URL(string: text) ?? URL(string: "http://localhost:5293")!
        let configuration = URLSessionConfiguration.ephemeral
        // Longer than the 20 s the computer holds a request for messages open.
        configuration.timeoutIntervalForRequest = 40
        urlSession = URLSession(configuration: configuration)
    }

    func start(_ apply: watchious_patches_callback?, _ report: watchious_text_callback?) {
        applyPatches = apply
        reportError = report
        WatchiousLiveWatch.start()
        let timer = DispatchSource.makeTimerSource(queue: sendQueue)
        timer.schedule(deadline: .now() + Self.batteryInterval, repeating: Self.batteryInterval)
        timer.setEventHandler { self.sendWatchSettings() }
        timer.resume()
        batteryTimer = timer
        Thread.detachNewThread { self.poll() }
    }

    // Only what has changed. Callable from any thread.
    func sendWatchSettings() {
        guard let id = lock.withLock({ sessionId }) else {
            return
        }
        sendQueue.async {
            let settings = WatchiousLiveWatch.settings()
            let changed = settings.filter { self.sentSettings[$0.key] != $0.value }
            // A session that started meanwhile has them all.
            guard !changed.isEmpty, id == self.lock.withLock({ self.sessionId }),
                  let body = try? JSONSerialization.data(withJSONObject: ["settings": changed]) else {
                return
            }
            self.sentSettings = settings
            self.post(id, body)
        }
    }

    // The completion comes once the app has it. Callable from any thread.
    func deliver(_ message: [String: Any], _ completion: @escaping () -> Void = {}) {
        lock.withLock { undelivered.append((message, completion)) }
        sendQueue.async { self.deliverWaiting() }
    }

    func send(_ message: [String: Any]) {
        guard let id = lock.withLock({ sessionId }),
              let body = try? JSONSerialization.data(withJSONObject: message) else {
            return
        }
        sendQueue.async { self.post(id, body) }
    }

    // Sensors read more often than the computer can be told, so it gets the latest of each. Callable from any thread.
    func send(reading: [Double], of sensor: String) {
        let isFirst = lock.withLock {
            defer { readings[sensor] = reading }
            return readings.isEmpty
        }
        guard isFirst else {
            return
        }
        sendQueue.async {
            let (id, latest) = self.lock.withLock {
                defer { self.readings = [:] }
                return (self.sessionId, self.readings)
            }
            // JSON has no NaN, which stands for a number that the watch doesn't know.
            let numbers = latest.mapValues { $0.map { $0.isNaN ? NSNull() as Any : $0 } }
            if let id, let body = try? JSONSerialization.data(withJSONObject: ["watch": ["readings": numbers]]) {
                self.post(id, body)
            }
        }
    }

    // On the sendQueue only.
    private func deliverWaiting() {
        while let (id, first) = lock.withLock({ sessionId.flatMap { id in undelivered.first.map { (id, $0) } } }) {
            guard let body = try? JSONSerialization.data(withJSONObject: first.message), post(id, body) else {
                return
            }
            _ = lock.withLock { undelivered.removeFirst() }
            first.completion()
        }
    }

    // Whether the app got it.
    @discardableResult
    private func post(_ session: String, _ body: Data) -> Bool {
        do {
            return try request("POST", "/live/events?session=\(session)", body: body) != nil
        } catch {
            hostLog.warning("An event didn't reach the computer: \(error.localizedDescription, privacy: .public)")
            return false
        }
    }

    private func poll() {
        while true {
            do {
                let id = try currentSession()
                sendQueue.async { self.deliverWaiting() }
                guard let answer = try request("GET", "/live/messages?session=\(id)&ack=\(lastSequence)", body: nil) else {
                    // The computer no longer knows the session: its app was restarted, so the screen starts over.
                    lock.withLock { sessionId = nil }
                    WatchiousLiveWatch.stopReading()
                    if hasShownPatches {
                        hasShownPatches = false
                        WatchiousLiveWatch.keepScreenOn(false)
                        DispatchQueue.main.async {
                            WatchiousStore.shared.reset()
                        }
                    }
                    continue
                }
                readMessages(answer)
            } catch {
                hostLog.warning("""
                    The computer at \(self.baseURL.absoluteString, privacy: .public) can't be reached \
                    (dotnet run -f net10.0 -- --live): \(error.localizedDescription, privacy: .public)
                    """)
                Thread.sleep(forTimeInterval: 2)
            }
        }
    }

    private func currentSession() throws -> String {
        if let id = lock.withLock({ sessionId }) {
            return id
        }
        let settings = WatchiousLiveWatch.settings()
        let start = try JSONSerialization.data(withJSONObject: [
            "device": WatchiousLiveWatch.describe(), "settings": settings, "features": WatchiousLiveWatch.allFeatures(),
        ])
        guard let answer = try request("POST", "/live/start?platform=watchos&languages=\(Locale.preferredLanguages.joined(separator: ","))&\(screenQuery)", body: start) else {
            throw URLError(.badServerResponse)
        }
        let id = String(decoding: answer, as: UTF8.self)
        lastSequence = 0
        lock.withLock { sessionId = id }
        sendQueue.async { self.sentSettings = settings }
        // What has changed since they were read.
        sendWatchSettings()
        return id
    }

    // The computer has no watch, so the app's IDeviceDisplay and IDeviceInfo describe this one.
    private var screenQuery: String {
        onMainThreadSync {
            let device = WKInterfaceDevice.current()
            let scale = device.screenScale
            let size = device.screenBounds.size
            return "width=\(size.width * scale)&height=\(size.height * scale)&density=\(scale)&isRound=false"
        }
    }

    // Each message is a kind byte, its little-endian sequence number and length, and its bytes. The computer sends again
    // what this host hasn't confirmed, as an answer can be lost on the way, so a message seen before is skipped.
    private func readMessages(_ answer: Data) {
        let bytes = [UInt8](answer)
        var offset = 0
        while offset + Self.headerBytes <= bytes.count {
            let kind = bytes[offset]
            let sequence = Self.littleEndian(bytes, at: offset + 1, as: Int64.self)
            let length = Int(Self.littleEndian(bytes, at: offset + 9, as: Int32.self))
            let start = offset + Self.headerBytes
            guard length >= 0, start + length <= bytes.count else {
                hostLog.error("A message from the computer is cut short; the computer sends it again.")
                return
            }
            let message = Array(bytes[start..<start + length])
            offset = start + length
            guard sequence > lastSequence else {
                continue
            }
            lastSequence = sequence
            switch kind {
            case Self.patchBatch:
                hasShownPatches = true
                message.withUnsafeBufferPointer { buffer in
                    applyPatches?(buffer.baseAddress, Int32(buffer.count))
                }
            case Self.json:
                receive(message)
            default:
                break
            }
        }
    }

    private static func littleEndian<T: FixedWidthInteger>(_ bytes: [UInt8], at offset: Int, as type: T.Type) -> T {
        var value: T = 0
        for index in 0..<MemoryLayout<T>.size {
            value |= T(truncatingIfNeeded: bytes[offset + index]) << (8 * index)
        }
        return value
    }

    // {"call": "haptics.play", "arguments": {...}} for the watch, or the app's error, {"error": "..."}, as the text .NET would report.
    private func receive(_ message: [UInt8]) {
        let object = try? JSONSerialization.jsonObject(with: Data(message)) as? [String: Any]
        if let api = object?["call"] as? String {
            let id = (object?["id"] as? NSNumber)?.int64Value ?? 0
            WatchiousLiveWatch.call(api, id, object?["arguments"] as? [String: Any] ?? [:])
            return
        }
        let text = Array((object?["error"] as? String ?? String(decoding: message, as: UTF8.self)).utf8)
        text.withUnsafeBufferPointer { buffer in
            reportError?(buffer.baseAddress, Int32(buffer.count))
        }
    }

    // The response's bytes, or nil when the computer doesn't know the session (404).
    private func request(_ method: String, _ path: String, body: Data?) throws -> Data? {
        guard let url = URL(string: baseURL.absoluteString.trimmingCharacters(in: CharacterSet(charactersIn: "/")) + path) else {
            throw URLError(.badURL)
        }
        var request = URLRequest(url: url)
        request.httpMethod = method
        if let body {
            request.httpBody = body
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }
        let done = DispatchSemaphore(value: 0)
        var result: Result<(Data, Int), Error> = .failure(URLError(.unknown))
        urlSession.dataTask(with: request) { data, response, error in
            if let error {
                result = .failure(error)
            } else {
                result = .success((data ?? Data(), (response as? HTTPURLResponse)?.statusCode ?? 0))
            }
            done.signal()
        }.resume()
        done.wait()
        let (data, status) = try result.get()
        if status == 404 {
            return nil
        }
        if status == 403 {
            throw LiveError.refusedToken
        }
        guard (200..<300).contains(status) else {
            throw URLError(.badServerResponse)
        }
        return data
    }
}

private enum LiveError: LocalizedError {
    case refusedToken

    var errorDescription: String? {
        "it refused the token: start this app with the one it printed (-p:WatchiousLiveToken)"
    }
}

// The functions .NET exports to the host in an app (Watchious.h), here talking to the computer.

@_cdecl("watchious_start_runtime")
public func watchiousLiveStartRuntime() {
}

@_cdecl("watchious_start")
public func watchiousLiveStart(_ applyPatches: watchious_patches_callback?, _ reportError: watchious_text_callback?) -> Int32 {
    WatchiousLiveConnection.shared.start(applyPatches, reportError)
    return 0
}

@_cdecl("watchious_dispatch")
public func watchiousLiveDispatch(_ eventHandlerId: UInt64, _ eventName: UnsafePointer<CChar>?, _ value: UnsafePointer<CChar>?) -> Int32 {
    let name = eventName.map { String(cString: $0) } ?? ""
    let valueText: Any = value.map { String(cString: $0) } ?? NSNull()
    WatchiousLiveConnection.shared.send(["id": eventHandlerId, "name": name, "value": valueText])
    return 0
}

@_cdecl("watchious_open_route")
public func watchiousLiveOpenRoute(_ routeOrLink: UnsafePointer<CChar>?) {
    if let routeOrLink {
        WatchiousLiveConnection.shared.deliver(["route": String(cString: routeOrLink)])
    }
}

@_cdecl("watchious_patches_applied")
public func watchiousLivePatchesApplied() {
    WatchiousLiveConnection.shared.send(["applied": true])
}

@_cdecl("watchious_patches_failed")
public func watchiousLivePatchesFailed(_ error: UnsafePointer<CChar>?) {
    WatchiousLiveConnection.shared.send(["failed": error.map { String(cString: $0) } ?? ""])
}
