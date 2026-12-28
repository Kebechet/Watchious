import Foundation
#if WATCHIOUS_LOCATION
import CoreLocation
#endif

// CLLocationManager behind IGeolocation. Token 0 is the foreground listening; any other token is a one-shot request. A
// position goes to C# as 8 doubles: latitude, longitude, altitude, horizontal and vertical accuracy, speed, course and
// the time in seconds since 1970, where a negative accuracy, speed or course is unknown, as in Core Location. The
// manager lives on the main thread, whose run loop delivers its updates.
//
// host-permission-flags.sh defines WATCHIOUS_LOCATION only when the app's Info.plist has NSLocationWhenInUseUsageDescription.
// Without it the host leaves Core Location out, since App Store Connect refuses an app whose code uses location
// without that text (ITMS-90683), and the functions below report location as left out.
#if WATCHIOUS_LOCATION
// watchOS doesn't tell a refusal of the location while the app isn't used from a question that never came.
private let askedForAlwaysKey = "watchious.askedForAlwaysLocation"

final class WatchiousLocation: NSObject, CLLocationManagerDelegate, @unchecked Sendable {
    static let shared = WatchiousLocation()

    private lazy var manager: CLLocationManager = {
        let manager = CLLocationManager()
        manager.delegate = self
        return manager
    }()
    private var authorizationCompletions: [@Sendable () -> Void] = []
    private var requestTokens: [Int64] = []
    private var isListening = false

    var isSupported: Bool {
        CLLocationManager.locationServicesEnabled()
    }

    // CLAuthorizationStatus with the flags of WatchOSPermissionStatus.
    var permissionStatus: Int32 {
        manager.authorizationStatus.rawValue
            | (manager.accuracyAuthorization == .reducedAccuracy ? 0x200 : 0)
            | (UserDefaults.standard.bool(forKey: askedForAlwaysKey) ? 0x400 : 0)
    }

    // Completes with the user's answer. watchOS asks only once.
    func requestAuthorization(_ completion: @escaping @Sendable () -> Void) {
        guard manager.authorizationStatus == .notDetermined else {
            completion()
            return
        }
        // The user can reset the watch's answers, and then it asks both questions again.
        UserDefaults.standard.removeObject(forKey: askedForAlwaysKey)
        authorizationCompletions.append(completion)
        manager.requestWhenInUseAuthorization()
    }

    #if WATCHIOUS_LOCATION_ALWAYS
    // Two questions: watchOS gives an app that asks for this one first only the location while the user uses it.
    func requestAlwaysAuthorization(_ completion: @escaping @Sendable () -> Void) {
        requestAuthorization {
            DispatchQueue.main.async {
                guard self.manager.authorizationStatus == .authorizedWhenInUse else {
                    completion()
                    return
                }
                UserDefaults.standard.set(true, forKey: askedForAlwaysKey)
                WatchiousQuestion.wait(completion)
                self.manager.requestAlwaysAuthorization()
            }
        }
    }
    #endif

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) {
        guard manager.authorizationStatus != .notDetermined else {
            return
        }
        let completions = authorizationCompletions
        authorizationCompletions.removeAll()
        for completion in completions {
            completion()
        }
    }

    // While listening, the next update answers it.
    func request(_ token: Int64, accuracy: CLLocationAccuracy) {
        requestTokens.append(token)
        if !isListening {
            manager.desiredAccuracy = accuracy
            manager.requestLocation()
        }
    }

    func cancel(_ token: Int64) {
        requestTokens.removeAll { $0 == token }
    }

    // Core Location ends an app that goes on in the background without this mode.
    static let canRunInBackground = (Bundle.main.object(forInfoDictionaryKey: "UIBackgroundModes") as? [String])?.contains("location") == true

    func startListening(accuracy: CLLocationAccuracy, inBackground: Bool) {
        manager.desiredAccuracy = accuracy
        manager.allowsBackgroundLocationUpdates = inBackground && Self.canRunInBackground
        isListening = true
        manager.startUpdatingLocation()
    }

    // stopUpdatingLocation also cancels a pending requestLocation, so one-shot requests still waiting (for the next
    // listening update, or from before the listening) ask again.
    func stopListening() {
        isListening = false
        manager.stopUpdatingLocation()
        manager.allowsBackgroundLocationUpdates = false
        if !requestTokens.isEmpty {
            manager.requestLocation()
        }
    }

    func lastKnown(_ values: UnsafeMutablePointer<Double>) -> Int32 {
        guard let location = manager.location else {
            return 0
        }
        write(location, to: values)
        return 1
    }

    func locationManager(_ manager: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        guard let location = locations.last, let callback = WatchiousEssentialsCallbacks.shared.location else {
            return
        }
        let tokens = requestTokens
        requestTokens.removeAll()
        var values = [Double](repeating: 0, count: 8)
        values.withUnsafeMutableBufferPointer { buffer in
            write(location, to: buffer.baseAddress!)
        }
        values.withUnsafeBufferPointer { buffer in
            for token in tokens {
                callback(token, buffer.baseAddress!)
            }
            if isListening {
                callback(0, buffer.baseAddress!)
            }
        }
    }

    // Code 1 is denied, 2 no position. While listening, Core Location keeps trying after locationUnknown, so that
    // fails only the one-shot requests.
    func locationManager(_ manager: CLLocationManager, didFailWithError error: Error) {
        let code = (error as? CLError)?.code
        let result: Int32 = code == .denied ? 1 : 2
        let tokens = requestTokens
        requestTokens.removeAll()
        for token in tokens {
            WatchiousEssentialsCallbacks.shared.locationFailed?(token, result)
        }
        if isListening && code != .locationUnknown {
            WatchiousEssentialsCallbacks.shared.locationFailed?(0, result)
        }
    }

    private func write(_ location: CLLocation, to values: UnsafeMutablePointer<Double>) {
        values[0] = location.coordinate.latitude
        values[1] = location.coordinate.longitude
        values[2] = location.altitude
        values[3] = location.horizontalAccuracy
        values[4] = location.verticalAccuracy
        values[5] = location.speed
        values[6] = location.course
        values[7] = location.timestamp.timeIntervalSince1970
    }
}

// 1 when location services are on, 0 when not, 2 when the host was built without location.
@_cdecl("watchious_location_is_supported")
public func watchiousLocationIsSupported() -> Int32 {
    WatchiousLocation.shared.isSupported ? 1 : 0
}

@_cdecl("watchious_location_request")
public func watchiousLocationRequest(_ token: Int64, _ accuracy: Double) {
    DispatchQueue.main.async {
        WatchiousLocation.shared.request(token, accuracy: accuracy)
    }
}

@_cdecl("watchious_location_cancel")
public func watchiousLocationCancel(_ token: Int64) {
    DispatchQueue.main.async {
        WatchiousLocation.shared.cancel(token)
    }
}

@_cdecl("watchious_location_can_run_in_background")
public func watchiousLocationCanRunInBackground() -> Int32 {
    WatchiousLocation.canRunInBackground ? 1 : 0
}

@_cdecl("watchious_location_start")
public func watchiousLocationStart(_ accuracy: Double, _ inBackground: Int32) {
    DispatchQueue.main.async {
        WatchiousLocation.shared.startListening(accuracy: accuracy, inBackground: inBackground != 0)
    }
}

@_cdecl("watchious_location_stop")
public func watchiousLocationStop() {
    DispatchQueue.main.async {
        WatchiousLocation.shared.stopListening()
    }
}

// Fills 8 doubles as a position update does; 0 when there is no position yet.
@_cdecl("watchious_location_last_known")
public func watchiousLocationLastKnown(_ values: UnsafeMutablePointer<Double>) -> Int32 {
    onMainThreadSync {
        WatchiousLocation.shared.lastKnown(values)
    }
}
#else
// C# checks watchious_location_is_supported first and reports the missing key; the others answer as if refused.
@_cdecl("watchious_location_is_supported")
public func watchiousLocationIsSupported() -> Int32 {
    2
}

@_cdecl("watchious_location_request")
public func watchiousLocationRequest(_ token: Int64, _ accuracy: Double) {
    WatchiousEssentialsCallbacks.shared.locationFailed?(token, 2)
}

@_cdecl("watchious_location_cancel")
public func watchiousLocationCancel(_ token: Int64) {
}

@_cdecl("watchious_location_can_run_in_background")
public func watchiousLocationCanRunInBackground() -> Int32 {
    0
}

@_cdecl("watchious_location_start")
public func watchiousLocationStart(_ accuracy: Double, _ inBackground: Int32) {
}

@_cdecl("watchious_location_stop")
public func watchiousLocationStop() {
}

@_cdecl("watchious_location_last_known")
public func watchiousLocationLastKnown(_ values: UnsafeMutablePointer<Double>) -> Int32 {
    0
}
#endif
