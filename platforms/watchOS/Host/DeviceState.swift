import Foundation
import WatchKit

// WatchOSDeviceState in WatchOSNative.cs: what the watch says about itself as a number, for IDeviceInfo, IBattery, IThermalStatus and
// IWaterLock.
private enum WatchiousDeviceState: Int32 {
    case isSimulator = 0
    case isWornOnRightWrist = 1
    case isCrownOnRightSide = 2
    case isLowPowerModeEnabled = 3
    case thermalState = 4
    case hasWaterLock = 5
    case isWaterLocked = 6

    // Both notifications come on any thread.
    var notification: Notification.Name? {
        switch self {
        case .isLowPowerModeEnabled:
            .NSProcessInfoPowerStateDidChange
        case .thermalState:
            ProcessInfo.thermalStateDidChangeNotification
        default:
            nil
        }
    }

    func read() -> Int32 {
        switch self {
        case .isSimulator:
            #if targetEnvironment(simulator)
            1
            #else
            0
            #endif
        case .isWornOnRightWrist:
            onMainThreadSync { WKInterfaceDevice.current().wristLocation == .right ? 1 : 0 }
        case .isCrownOnRightSide:
            onMainThreadSync { WKInterfaceDevice.current().crownOrientation == .right ? 1 : 0 }
        case .isLowPowerModeEnabled:
            ProcessInfo.processInfo.isLowPowerModeEnabled ? 1 : 0
        case .thermalState:
            Int32(ProcessInfo.processInfo.thermalState.rawValue)
        case .hasWaterLock:
            onMainThreadSync { WKInterfaceDevice.current().waterResistanceRating == .wr50 ? 1 : 0 }
        case .isWaterLocked:
            onMainThreadSync { WKInterfaceDevice.current().isWaterLockEnabled ? 1 : 0 }
        }
    }
}

private final class WatchiousDeviceStateObserver: @unchecked Sendable {
    static let shared = WatchiousDeviceStateObserver()

    private let lock = NSLock()
    private var observers: [WatchiousDeviceState: NSObjectProtocol] = [:]

    func observe(_ state: WatchiousDeviceState, isOn: Bool) {
        lock.withLock {
            if let observer = observers.removeValue(forKey: state) {
                NotificationCenter.default.removeObserver(observer)
            }
            guard isOn, let notification = state.notification else {
                return
            }
            observers[state] = NotificationCenter.default.addObserver(forName: notification, object: nil, queue: nil) { _ in
                WatchiousEssentialsCallbacks.shared.deviceState?(state.rawValue)
            }
        }
    }
}

@_cdecl("watchious_device_state")
public func watchiousDeviceState(_ state: Int32) -> Int32 {
    WatchiousDeviceState(rawValue: state)?.read() ?? 0
}

@_cdecl("watchious_device_state_observe")
public func watchiousDeviceStateObserve(_ state: Int32, _ isOn: Int32) {
    guard let state = WatchiousDeviceState(rawValue: state) else {
        return
    }
    WatchiousDeviceStateObserver.shared.observe(state, isOn: isOn != 0)
}

@_cdecl("watchious_water_lock_enable")
public func watchiousWaterLockEnable() {
    DispatchQueue.main.async {
        WKInterfaceDevice.current().enableWaterLock()
    }
}
