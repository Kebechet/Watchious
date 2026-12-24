import Foundation
import HealthKit
import os
#if WATCHIOUS_LOCATION
import CoreLocation
#endif

// The user's way during a workout with WorkoutOptions.RecordRoute: Core Location's positions go to C#, and into the route that
// HealthKit saves with the workout.

// 8 numbers for each position, as RouteEncoding of Watchious.Health reads them, and how many numbers there are.
public typealias WatchiousLocationsCallback = @convention(c) (UnsafePointer<Double>, Int32) -> Void

// Watchious.Health.HealthKitBackend.LocationAccess
enum WorkoutLocationAccess: Int32 {
    case allowed = 0
    case notDeclared = 1
    case turnedOff = 2
    case notAllowed = 3
}

#if WATCHIOUS_LOCATION
// On the main thread.
final class WatchiousWorkoutRoute: NSObject, CLLocationManagerDelegate, @unchecked Sendable {
    static let shared = WatchiousWorkoutRoute()

    var onLocations: WatchiousLocationsCallback?

    private lazy var manager: CLLocationManager = {
        let manager = CLLocationManager()
        manager.delegate = self
        manager.desiredAccuracy = kCLLocationAccuracyBest
        manager.activityType = .fitness
        return manager
    }()
    private var authorizationHandlers: [() -> Void] = []
    private var session: HKWorkoutSession?
    private var startDate = Date.distantPast
    // Nil when the user doesn't let the app save routes: C# gets the positions all the same.
    private var builder: HKWorkoutRouteBuilder?

    func getAccess(_ completion: @escaping @Sendable (WorkoutLocationAccess) -> Void) {
        guard isDeclared else {
            completion(.notDeclared)
            return
        }
        let allowed: WorkoutLocationAccess = isAllowed ? .allowed : .notAllowed
        // It can block, so not on the main thread, as Apple says.
        DispatchQueue.global().async {
            completion(CLLocationManager.locationServicesEnabled() ? allowed : .turnedOff)
        }
    }

    // Core Location ends an app that sets allowsBackgroundLocationUpdates without this mode.
    private var isDeclared: Bool {
        let modes = Bundle.main.object(forInfoDictionaryKey: "UIBackgroundModes") as? [String]
        return modes?.contains("location") == true
    }

    private var isAllowed: Bool {
        let status = manager.authorizationStatus
        return (status == .authorizedWhenInUse || status == .authorizedAlways) && manager.accuracyAuthorization == .fullAccuracy
    }

    // The location first, and only with it whether the app may save the route.
    func requestAuthorization(_ store: HKHealthStore, _ completion: @escaping (Error?) -> Void) {
        guard isDeclared else {
            completion(nil)
            return
        }
        requestLocation {
            if self.isAllowed {
                // HealthKit throws for routes alone, and doesn't ask again about the workouts.
                let types: Set<HKSampleType> = [HKObjectType.workoutType(), HKSeriesType.workoutRoute()]
                store.requestAuthorization(toShare: types, read: []) { _, error in completion(error) }
            } else {
                completion(nil)
            }
        }
    }

    private func requestLocation(_ handler: @escaping () -> Void) {
        if manager.authorizationStatus == .notDetermined {
            authorizationHandlers.append(handler)
            manager.requestWhenInUseAuthorization()
        } else {
            handler()
        }
    }

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) {
        guard manager.authorizationStatus != .notDetermined else {
            return
        }
        let handlers = authorizationHandlers
        authorizationHandlers.removeAll()
        for handler in handlers {
            handler()
        }
    }

    // workoutBuilder finishes and saves the route together with the workout. It is nil for a workout that isn't saved.
    func start(_ session: HKWorkoutSession, _ workoutBuilder: HKLiveWorkoutBuilder?, _ store: HKHealthStore) {
        self.session = session
        startDate = session.startDate ?? Date()
        let mayShare = store.authorizationStatus(for: HKSeriesType.workoutRoute()) == .sharingAuthorized
        builder = mayShare ? workoutBuilder?.seriesBuilder(for: HKSeriesType.workoutRoute()) as? HKWorkoutRouteBuilder : nil
        manager.allowsBackgroundLocationUpdates = true
        manager.startUpdatingLocation()
    }

    func stop() {
        guard session != nil else {
            return
        }
        manager.stopUpdatingLocation()
        manager.allowsBackgroundLocationUpdates = false
        session = nil
        builder = nil
    }

    func locationManager(_ manager: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        guard session?.state == .running else {
            return
        }
        // Core Location begins with a position from before, and Apple says to leave out one of more than 50 meters:
        // https://developer.apple.com/documentation/healthkit/creating-a-workout-route
        let locations = locations.filter { $0.timestamp >= startDate && $0.horizontalAccuracy >= 0 && $0.horizontalAccuracy <= 50 }
        guard !locations.isEmpty else {
            return
        }
        let numbers = locations.flatMap(encode)
        onLocations?(numbers, Int32(numbers.count))
        builder?.insertRouteData(locations) { isInserted, error in
            guard !isInserted else {
                return
            }
            hostLog.error("The route can't be saved any more: \(error?.localizedDescription ?? "", privacy: .public)")
            // HealthKit takes nothing after an error.
            DispatchQueue.main.async {
                self.builder = nil
            }
        }
    }

    // Core Location goes on after an error, and tells one while it still looks for the position.
    func locationManager(_ manager: CLLocationManager, didFailWithError error: Error) {
        if (error as? CLError)?.code != .locationUnknown {
            hostLog.error("The workout has no positions: \(error.localizedDescription, privacy: .public)")
        }
    }

    private func encode(_ location: CLLocation) -> [Double] {
        [
            location.coordinate.latitude,
            location.coordinate.longitude,
            location.verticalAccuracy > 0 ? location.altitude : .nan,
            location.horizontalAccuracy,
            location.verticalAccuracy > 0 ? location.verticalAccuracy : .nan,
            location.speed >= 0 ? location.speed : .nan,
            location.course >= 0 ? location.course : .nan,
            location.timestamp.timeIntervalSince1970
        ]
    }
}
#else
// As in the host's Location.swift: App Store Connect refuses an app whose code uses location without a text that explains it.
final class WatchiousWorkoutRoute: @unchecked Sendable {
    static let shared = WatchiousWorkoutRoute()

    var onLocations: WatchiousLocationsCallback?

    func getAccess(_ completion: @escaping @Sendable (WorkoutLocationAccess) -> Void) {
        completion(.notDeclared)
    }

    func requestAuthorization(_ store: HKHealthStore, _ completion: @escaping (Error?) -> Void) {
        completion(nil)
    }

    func start(_ session: HKWorkoutSession, _ workoutBuilder: HKLiveWorkoutBuilder?, _ store: HKHealthStore) {
    }

    func stop() {
    }
}
#endif
