import Foundation
import Observation
import os

// Something no error boundary in the app caught. The details are the exception, which only a debug build gives.
struct HostError {
    let details: String?
}

@MainActor
@Observable
final class WatchiousStore {
    static let shared = WatchiousStore()

    let tree = UiTree()
    private(set) var lastError: HostError?
    // DebugAutomation's stand-in for the back button, which the simulator CLI can't tap.
    private(set) var automatedBackCount = 0

    func apply(_ patches: Data) {
        do {
            try tree.apply(patches)
        } catch {
            // .NET logs it and draws the whole screen again.
            watchious_patches_failed(String(describing: error))
            return
        }
        // Until now .NET kept the event handler ids this batch replaced: the controls on the display still sent them.
        watchious_patches_applied()
    }

    // Live mode (platforms/watchOS/Live): the app on the computer was restarted, and builds its screen again from nothing.
    func reset() {
        tree.reset()
        lastError = nil
    }

    func goBackLikeTheBackButton() {
        automatedBackCount += 1
    }

    // .NET's error, which it has logged itself.
    func show(_ error: HostError) {
        lastError = error
    }

    func dismissError() {
        lastError = nil
    }

    // The host's own error.
    func report(_ error: String) {
        hostLog.error("\(error, privacy: .public)")
        #if DEBUG
        lastError = HostError(details: error)
        #else
        lastError = HostError(details: nil)
        #endif
    }

    func dispatch(_ eventHandlerId: UInt64, _ eventName: String, value: String? = nil) {
        let result: Int32
        if let value {
            result = watchious_dispatch(eventHandlerId, eventName, value)
        } else {
            result = watchious_dispatch(eventHandlerId, eventName, nil)
        }
        if result != 0 {
            report("watchious_dispatch(\(eventName)) returned \(result)")
        }
    }

    func firstNode(ofType type: String) -> UiNode? {
        tree.root.first(ofType: type)
    }
}

private func copyText(_ bytes: UnsafePointer<UInt8>?, _ length: Int32) -> Data? {
    guard let bytes else {
        return nil
    }
    return Data(bytes: bytes, count: Int(length))
}

// Called on the thread .NET rendered on. The main queue keeps the batches in order.
let watchiousPatchesCallback: watchious_patches_callback = { bytes, length in
    guard let data = copyText(bytes, length) else {
        return
    }
    DispatchQueue.main.async {
        WatchiousStore.shared.apply(data)
    }
}

let watchiousErrorCallback: watchious_text_callback = { utf8, length in
    let error = HostError(details: copyText(utf8, length).map { String(decoding: $0, as: UTF8.self) })
    DispatchQueue.main.async {
        WatchiousStore.shared.show(error)
    }
}
