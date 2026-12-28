import Foundation

// What a tap on one of the app's controls does (WatchOSControlFiles.cs in Watchious.Doctor writes the intents that call these).

@MainActor
func openWatchiousControl(_ route: String) {
    watchious_open_route(route)
}

@MainActor
func setWatchiousControl(_ id: String, isOn: Bool) async {
    await ControlTaps.shared.set(id, isOn: isOn)
}

private typealias TapCallback = @convention(c) (Int64, UnsafePointer<CChar>, Int32) -> Void

// For AppleControlSurface.cs, which gives a tap to the app's IControlToggle.
@MainActor
private final class ControlTaps {
    static let shared = ControlTaps()

    private var callback: TapCallback?
    private var waiting: [CheckedContinuation<Void, Never>] = []

    func listen(_ callback: @escaping TapCallback) {
        self.callback = callback
        for continuation in waiting {
            continuation.resume()
        }
        waiting = []
    }

    func set(_ id: String, isOn: Bool) async {
        // watchOS starts a closed app for the tap, and the app's C# services take a moment to start.
        if callback == nil {
            await withCheckedContinuation { waiting.append($0) }
        }
        await WatchiousPendingWork.shared.run { token in
            id.withCString { callback?(token, $0, isOn ? 1 : 0) }
        }
    }
}

@_cdecl("watchious_controls_listen")
public func listenToControlTaps(_ callback: @escaping @convention(c) (Int64, UnsafePointer<CChar>, Int32) -> Void) {
    Task { @MainActor in
        ControlTaps.shared.listen(callback)
    }
}
