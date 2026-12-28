import Foundation
import UserNotifications

// The watch for the app on the computer: what it says of itself, by the names of Watchious.Preview's PreviewSettings.cs, and what the
// app has it do (LiveWatch.cs there). In an app without live mode Watchious.Hosts.watchOS calls the same functions of the host from C#.
enum WatchiousLiveWatch {
    // In the order of their numbers in the host.
    private static let appStates = ["Active", "Inactive", "Background"]
    private static let heats = ["Nominal", "Fair", "Serious", "Critical"]
    private static let batteryStates = ["Unknown", "Charging", "Discharging", "Full"]
    private static let accessibilityBits = ["ReduceMotion", "ReduceTransparency", "HighContrast", "ScreenReader"]
    private static let sensors = [
        "Accelerometer", "Gyroscope", "Magnetometer", "Compass", "Barometer", "OrientationSensor", pedometer, "Altimeter", "DeviceMotion",
    ]
    private static let pedometer = "Pedometer"
    private static let pedometerMetrics = ["Steps", "Distance", "Floors", "Cadence", "Speed"]
    private static let sensorIntervals = ["UI": 0.06, "Game": 0.02, "Fastest": 0.01]
    // In metres. Core Location's best is -1.
    private static let accuracies: [String: Double] = ["Lowest": 3000, "Low": 1000, "High": 10, "Best": -1]
    // Those that the host has the code for (host-permission-flags.sh), with their numbers there.
    private static let permissions: [String: Int32] = {
        var permissions: [String: Int32] = ["Permissions.PostNotifications": 2]
        #if WATCHIOUS_LOCATION
        permissions["Permissions.LocationWhenInUse"] = 0
        #endif
        #if WATCHIOUS_LOCATION_ALWAYS
        permissions["Permissions.LocationAlways"] = 1
        #endif
        #if WATCHIOUS_MICROPHONE
        permissions["Permissions.Microphone"] = 3
        #endif
        #if WATCHIOUS_BLUETOOTH
        permissions["Permissions.Bluetooth"] = 4
        #endif
        // watchOS asks for the motion data only on a watch that counts steps, which the simulator doesn't.
        if features.contains(pedometer) {
            permissions["Permissions.Motion"] = 5
        }
        return permissions
    }()
    private static let features: [String] = sensors.enumerated().filter { watchiousSensorIsSupported(Int32($0.offset)) == 1 }.map(\.element)
        + pedometerMetrics.enumerated().filter { watchiousPedometerMetrics() & (1 << Int32($0.offset)) != 0 }.map { "\(pedometer).\($0.element)" }
        + (watchiousLocationIsSupported() == 1 ? ["Location", "Gps"] : []) + ["Notifications"]

    static func start() {
        watchiousEssentialsSetCallbacks(
            { question, result in WatchiousLiveWatch.answer(question, result) },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            {},
            { WatchiousLiveConnection.shared.sendWatchSettings() },
            { _ in WatchiousLiveConnection.shared.sendWatchSettings() },
            { question, values in WatchiousLiveWatch.receive(position: WatchiousLiveWatch.describe(position: values), for: question) },
            { question, error in WatchiousLiveWatch.receive(locationError: error, for: question) },
            { sensor, values, count in
                let numbers = Array(UnsafeBufferPointer(start: values, count: Int(count)))
                WatchiousLiveConnection.shared.send(reading: numbers, of: WatchiousLiveWatch.sensors[Int(sensor)])
            },
            { token, response in WatchiousLiveWatch.receive(notificationResponse: String(cString: response), token) },
            // The app on the computer can't name them before this app's scenes start.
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

    // What the watch has of what not every one does, and the permissions that it can ask for (LiveWatch.cs).
    static func allFeatures() -> [String] {
        features + permissions.keys
    }

    // For an app that isn't there any more.
    static func stopReading() {
        for sensor in sensors.indices {
            watchiousSensorStop(Int32(sensor))
        }
        watchiousLocationStop()
    }

    // A call with an id waits for an answer.
    static func call(_ api: String, _ id: Int64, _ arguments: [String: Any]) {
        let accuracy = accuracies[arguments["accuracy"] as? String ?? ""] ?? 100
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
        case "sensors.start":
            if let sensor = sensorNumber(arguments) {
                _ = watchiousSensorStart(sensor, sensorIntervals[arguments["speed"] as? String ?? ""] ?? 0.2)
            }
        case "sensors.stop":
            if let sensor = sensorNumber(arguments) {
                watchiousSensorStop(sensor)
            }
        case "permissions.check":
            watchiousPermissionStatus(permissionNumber(arguments), id)
        case "permissions.request":
            watchiousPermissionRequest(permissionNumber(arguments), 0, id)
        case "location.last":
            var values = [Double](repeating: 0, count: 8)
            answer(id, watchiousLocationLastKnown(&values) == 0 ? NSNull() : describe(position: values))
        case "location.get":
            watchiousLocationRequest(id, accuracy)
        case "location.cancel":
            watchiousLocationCancel((arguments["id"] as? NSNumber)?.int64Value ?? 0)
        case "location.start":
            watchiousLocationStart(accuracy, 0)
            answer(id, true)
        case "location.stop":
            watchiousLocationStop()
        case "notifications.start":
            UNUserNotificationCenter.current().removeAllPendingNotificationRequests()
            watchiousNotificationsSetCategories(json(arguments["categories"] ?? []))
        case "notifications.show":
            showNotification(id, arguments)
        case "notifications.cancel":
            watchiousNotificationsCancel((arguments["id"] as? NSNumber)?.int32Value ?? 0)
        case "notifications.cancelAll":
            watchiousNotificationsCancelAll()
        default:
            // The app's Watchious is a newer one than this live host's.
            let text = "This live host doesn't know \(api). dotnet build -t:WatchiousLive builds the app's own."
            hostLog.warning("\(text, privacy: .public)")
            WatchiousLiveConnection.shared.send(["watch": ["answer": id, "error": text]])
        }
    }

    private static func sensorNumber(_ arguments: [String: Any]) -> Int32? {
        sensors.firstIndex { $0 == arguments["sensor"] as? String }.map(Int32.init)
    }

    private static func permissionNumber(_ arguments: [String: Any]) -> Int32 {
        permissions[arguments["permission"] as? String ?? ""] ?? -1
    }

    private static func answer(_ question: Int64, _ result: Any) {
        WatchiousLiveConnection.shared.send(["watch": ["answer": question, "result": result]])
    }

    // Its picture comes along, as the file is on the computer.
    private static func showNotification(_ question: Int64, _ arguments: [String: Any]) {
        var notification = arguments["notification"] as? [String: Any] ?? [:]
        var file: URL?
        if let picture = (arguments["picture"] as? String).flatMap({ Data(base64Encoded: $0) }) {
            let url = FileManager.default.temporaryDirectory
                .appendingPathComponent(UUID().uuidString)
                .appendingPathExtension(arguments["pictureExtension"] as? String ?? "")
            try? picture.write(to: url)
            notification["imagePath"] = url.path
            file = url
        }
        watchiousNotificationsShow(json(notification), question)
        // The host has made a copy for watchOS.
        if let file {
            try? FileManager.default.removeItem(at: file)
        }
    }

    // watchOS may suspend the live host once the host knows that the app has the response.
    private static func receive(notificationResponse json: String, _ token: Int64) {
        let response = (try? JSONSerialization.jsonObject(with: Data(json.utf8))) ?? [String: Any]()
        WatchiousLiveConnection.shared.deliver(["watch": ["notificationResponse": response]]) {
            watchiousWorkDone(token)
        }
    }

    private static func json(_ value: Any) -> String {
        String(decoding: (try? JSONSerialization.data(withJSONObject: value)) ?? Data(), as: UTF8.self)
    }

    // Question 0 is the listening.
    private static func receive(position: [String: Any], for question: Int64) {
        if question == 0 {
            WatchiousLiveConnection.shared.send(["watch": ["location": position]])
        } else {
            answer(question, position)
        }
    }

    private static func receive(locationError error: Int32, for question: Int64) {
        if question == 0 {
            WatchiousLiveConnection.shared.send(["watch": ["locationFailed": error == 1 ? "Unauthorized" : "PositionUnavailable"]])
        } else {
            answer(question, NSNull())
        }
    }

    // The names of Watchious.Essentials' Location. One that is missing is unknown, which Core Location says with a negative number, for
    // the altitude with that of its accuracy (WatchOSGeolocation.cs).
    private static func describe(position values: UnsafePointer<Double>) -> [String: Any] {
        var position: [String: Any] = [
            "latitude": values[0],
            "longitude": values[1],
            "timestamp": Date(timeIntervalSince1970: values[7]).formatted(Date.ISO8601FormatStyle(includingFractionalSeconds: true)),
        ]
        if values[4] >= 0 {
            position["altitude"] = values[2]
        }
        for (name, index) in [("accuracy", 3), ("verticalAccuracy", 4), ("speed", 5), ("course", 6)] where values[index] >= 0 {
            position[name] = values[index]
        }
        return position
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
