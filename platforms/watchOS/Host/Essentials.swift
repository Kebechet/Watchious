import Foundation
import WatchKit

// C functions behind Watchious.Hosts.watchOS's watch APIs (Essentials/WatchOSNative.cs). C# calls them through
// P/Invoke into the app itself, so WatchKit, which has no .NET binding, needs no binding.

// WatchKit's device object belongs to the main thread. C# may call from it (event handlers run there), so a
// synchronous hop is taken only from another thread.
private func onMainThread<T>(_ body: () -> T) -> T {
    Thread.isMainThread ? body() : DispatchQueue.main.sync(execute: body)
}

// The values of Watchious.Essentials.HapticFeedback.
func watchiousHapticType(_ feedback: Int32) -> WKHapticType {
    switch feedback {
    case 1:
        .success
    case 2:
        .failure
    case 3:
        .notification
    case 4:
        .start
    case 5:
        .stop
    case 6:
        .retry
    case 7:
        .directionUp
    case 8:
        .directionDown
    case 9:
        .navigationLeftTurn
    case 10:
        .navigationRightTurn
    case 11:
        .navigationGenericManeuver
    default:
        .click
    }
}

@_cdecl("watchious_haptics_play")
public func watchiousHapticsPlay(_ feedback: Int32) {
    let type = watchiousHapticType(feedback)
    DispatchQueue.main.async {
        WKInterfaceDevice.current().play(type)
    }
}

// The caller frees the string.
@_cdecl("watchious_device_string")
public func watchiousDeviceString(_ field: Int32) -> UnsafeMutablePointer<CChar>? {
    let value = switch field {
    case 0:
        modelIdentifier()
    case 1:
        onMainThread { WKInterfaceDevice.current().systemVersion }
    default:
        onMainThread { WKInterfaceDevice.current().name }
    }
    return strdup(value)
}

// "Watch7,1". The simulator reports the Mac's CPU instead, and names the simulated watch in its environment.
private func modelIdentifier() -> String {
    if let simulated = ProcessInfo.processInfo.environment["SIMULATOR_MODEL_IDENTIFIER"] {
        return simulated
    }
    var system = utsname()
    uname(&system)
    return withUnsafeBytes(of: &system.machine) { bytes in
        String(decoding: bytes.prefix { $0 != 0 }, as: UTF8.self)
    }
}

// Three numbers: the screen's width and height in pixels, and the pixels of a point.
@_cdecl("watchious_display_info")
public func watchiousDisplayInfo(_ values: UnsafeMutablePointer<Double>) {
    let numbers = onMainThread {
        let device = WKInterfaceDevice.current()
        let scale = device.screenScale
        return [device.screenBounds.width * scale, device.screenBounds.height * scale, scale].map(Double.init)
    }
    values.update(from: numbers, count: numbers.count)
}

@_cdecl("watchious_battery_level")
public func watchiousBatteryLevel() -> Float {
    onMainThread {
        let device = WKInterfaceDevice.current()
        device.isBatteryMonitoringEnabled = true
        return device.batteryLevel
    }
}

@_cdecl("watchious_battery_state")
public func watchiousBatteryState() -> Int32 {
    onMainThread {
        let device = WKInterfaceDevice.current()
        device.isBatteryMonitoringEnabled = true
        switch device.batteryState {
        case .charging:
            return 1
        case .unplugged:
            return 2
        case .full:
            return 3
        default:
            return 0
        }
    }
}

// The Watchious inspector to mirror the app to: --watchious-inspector=http://host:5292/<token>/inspector/app. The caller
// frees the string. Debug builds only: the inspector sees the app's screens and taps in them.
@_cdecl("watchious_inspector_url")
public func watchiousInspectorUrl() -> UnsafeMutablePointer<CChar>? {
    #if DEBUG
    let prefix = "--watchious-inspector="
    guard let argument = ProcessInfo.processInfo.arguments.first(where: { $0.hasPrefix(prefix) }) else {
        return nil
    }
    return strdup(String(argument.dropFirst(prefix.count)))
    #else
    return nil
    #endif
}

// Watchious's own suite, so clearing it leaves the app's other defaults alone.
private let preferencesSuite = "watchious"
private let preferences = UserDefaults(suiteName: preferencesSuite) ?? .standard

// The caller frees the string.
@_cdecl("watchious_preferences_get")
public func watchiousPreferencesGet(_ key: UnsafePointer<CChar>) -> UnsafeMutablePointer<CChar>? {
    guard let value = preferences.string(forKey: String(cString: key)) else {
        return nil
    }
    return strdup(value)
}

@_cdecl("watchious_preferences_set")
public func watchiousPreferencesSet(_ key: UnsafePointer<CChar>, _ value: UnsafePointer<CChar>) {
    preferences.set(String(cString: value), forKey: String(cString: key))
}

@_cdecl("watchious_preferences_remove")
public func watchiousPreferencesRemove(_ key: UnsafePointer<CChar>) {
    preferences.removeObject(forKey: String(cString: key))
}

@_cdecl("watchious_preferences_contains")
public func watchiousPreferencesContains(_ key: UnsafePointer<CChar>) -> Int32 {
    preferences.object(forKey: String(cString: key)) == nil ? 0 : 1
}

@_cdecl("watchious_preferences_clear")
public func watchiousPreferencesClear() {
    preferences.removePersistentDomain(forName: preferencesSuite)
}
