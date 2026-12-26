import Foundation

// The watch for the app on the computer: what it says of itself, by the names of Watchious.Preview's PreviewSettings.cs, and what the
// app has it do (LiveWatch.cs there). In an app without live mode Watchious.Hosts.watchOS calls the same functions of the host from C#.
enum WatchiousLiveWatch {
    // In the order of their numbers in the host.
    private static let appStates = ["Active", "Inactive", "Background"]
    private static let heats = ["Nominal", "Fair", "Serious", "Critical"]
    private static let batteryStates = ["Unknown", "Charging", "Discharging", "Full"]
    private static let accessibilityBits = ["ReduceMotion", "ReduceTransparency", "HighContrast", "ScreenReader"]

    static func start() {
        watchiousEssentialsSetCallbacks(
            { _, _ in },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            {},
            { WatchiousLiveConnection.shared.sendWatchSettings() },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            { _, _ in },
            { _, _ in },
            { _, _, _, _, _ in },
            { _, _ in },
            { _ in },
            { _, _ in },
            { _, _ in }
        )
        WatchiousDeviceStateObserver.shared.observe(.isLowPowerModeEnabled, isOn: true)
        WatchiousDeviceStateObserver.shared.observe(.thermalState, isOn: true)
    }

    // PreviewDevice.cs.
    static func describe() -> [String: Any] {
        [
            "manufacturer": "Apple",
            "model": deviceString(0),
            "name": deviceString(2),
            "systemVersion": deviceString(1),
            "isVirtual": WatchiousDeviceState.isSimulator.read() == 1,
            "wristSide": WatchiousDeviceState.isWornOnRightWrist.read() == 1 ? "Right" : "Left",
            "crownSide": WatchiousDeviceState.isCrownOnRightSide.read() == 1 ? "Right" : "Left",
        ]
    }

    static func settings() -> [String: String] {
        let accessibility = watchiousAccessibilitySettings()
        var settings = [
            "app": appStates[Int(watchiousAppState())],
            "ambient": String(watchiousIsLuminanceReduced() == 1),
            "powerSaving": String(WatchiousDeviceState.isLowPowerModeEnabled.read() == 1),
            "heat": heats[Int(WatchiousDeviceState.thermalState.read())],
            "accessibility": accessibilityBits.enumerated().filter { accessibility & (1 << $0.offset) != 0 }.map(\.element).joined(separator: ","),
        ]
        let level = watchiousBatteryLevel()
        // The simulator has no battery, so there the one on the computer's page stays.
        guard level >= 0 else {
            return settings
        }
        let state = batteryStates[Int(watchiousBatteryState())]
        // WatchOSBattery in C# has the reason.
        let isCharging = state == "Charging" || state == "Full"
        settings["battery"] = String(Int((level * 100).rounded()))
        settings["charging"] = String(isCharging)
        settings["batteryState"] = state
        settings["powerSource"] = isCharging ? "Wireless" : state == "Discharging" ? "Battery" : "Unknown"
        return settings
    }

    static func call(_ api: String, _ arguments: [String: Any]) {
        switch api {
        case "haptics.play":
            watchiousHapticsPlay(Int32(arguments["feedback"] as? Int ?? 0))
        case "screen.keepOn":
            keepScreenOn(arguments["isOn"] as? Bool ?? false)
        case "screenReader.announce":
            watchiousAccessibilityAnnounce(arguments["text"] as? String ?? "")
        case "ambient.observe":
            // The host does so in any case.
            break
        default:
            // The app's Watchious is a newer one than this live host's.
            hostLog.warning("This live host doesn't know \(api, privacy: .public). dotnet build -t:WatchiousLive builds the app's own.")
        }
    }

    static func keepScreenOn(_ isOn: Bool) {
        if watchiousDisplayKeepOn(isOn ? 1 : 0) != 0 {
            hostLog.warning("""
                KeepScreenOn needs an extended runtime session on watchOS, whose kind the app's csproj names: WatchiousRuntimeSession, \
                with SelfCare, Mindfulness or PhysicalTherapy. The app itself gets a FeatureNotSupportedException.
                """)
        }
    }

    private static func deviceString(_ field: Int32) -> String {
        guard let text = watchiousDeviceString(field) else {
            return ""
        }
        defer { free(text) }
        return String(cString: text)
    }
}
