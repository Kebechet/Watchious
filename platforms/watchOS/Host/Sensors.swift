import CoreMotion
import Foundation
import os
#if WATCHIOUS_LOCATION
import CoreLocation
#endif

// Core Motion, and Core Location's heading for the compass, behind the sensors. Kinds are Watchious.Hosts.watchOS's
// WatchOSSensorKind: 0 accelerometer, 1 gyroscope, 2 magnetometer, 3 compass, 4 barometer, 5 orientation, 6 pedometer, 7 altimeter,
// 8 device motion (gravity and the user's own acceleration). Readings arrive on a queue of their own and go to C# as numbers
// (SensorNumbers.cs), NaN for one that isn't known.
//
// As for location (Location.swift), the compass is built in only with WATCHIOUS_LOCATION, and the barometer, the altimeter and
// the pedometer, which read motion data, only with WATCHIOUS_MOTION_DATA, which host-permission-flags.sh defines when the app's
// Info.plist has NSMotionUsageDescription: App Store Connect refuses code that uses them without the text (ITMS-90683). The
// accelerometer, gyroscope, magnetometer and device motion need no permission.
final class WatchiousSensors: NSObject, @unchecked Sendable {
    static let shared = WatchiousSensors()

    private let motion = CMMotionManager()
    #if WATCHIOUS_MOTION_DATA
    private let barometer = CMAltimeter()
    private let altimeter = CMAltimeter()
    // On the queue only.
    private var relativeAltitude: Double?
    private var absoluteAltitude: CMAbsoluteAltitudeData?
    private let pedometer = CMPedometer()
    #endif
    private let queue: OperationQueue = {
        let queue = OperationQueue()
        queue.name = "watchious.sensors"
        queue.maxConcurrentOperationCount = 1
        return queue
    }()
    #if WATCHIOUS_LOCATION
    private lazy var headingManager: CLLocationManager = {
        let manager = CLLocationManager()
        manager.delegate = self
        return manager
    }()
    #endif
    // The gyroscope (without a raw one), the orientation and device motion share Core Motion's single stream of it.
    private let lock = NSLock()
    private var deviceMotionIntervals: [Int32: Double] = [:]

    #if targetEnvironment(simulator)
    // The simulator has no motion sensors. Those that Swift code of the app reports instead, as tests/Watchious.Device.Tests
    // does.
    var simulated: Set<Int32> = []
    #endif

    // 1 when this watch has it, 0 when it doesn't, 2 when the host was built without it (see above).
    func support(_ kind: Int32) -> Int32 {
        #if targetEnvironment(simulator)
        if simulated.contains(kind) {
            return 1
        }
        #endif
        switch kind {
        case 0:
            return motion.isAccelerometerAvailable ? 1 : 0
        case 1:
            return motion.isGyroAvailable || motion.isDeviceMotionAvailable ? 1 : 0
        case 2:
            return motion.isMagnetometerAvailable ? 1 : 0
        case 3:
            #if WATCHIOUS_LOCATION
            return CLLocationManager.headingAvailable() ? 1 : 0
            #else
            return 2
            #endif
        case 4, 7:
            #if WATCHIOUS_MOTION_DATA
            return CMAltimeter.isRelativeAltitudeAvailable() ? 1 : 0
            #else
            return 2
            #endif
        case 5, 8:
            return motion.isDeviceMotionAvailable ? 1 : 0
        case 6:
            #if WATCHIOUS_MOTION_DATA
            return CMPedometer.isStepCountingAvailable() ? 1 : 0
            #else
            return 2
            #endif
        default:
            return 0
        }
    }

    // 0 when started, 2 when the host was built without it.
    func start(_ kind: Int32, interval: Double) -> Int32 {
        switch kind {
        case 0:
            motion.accelerometerUpdateInterval = interval
            motion.startAccelerometerUpdates(to: queue) { data, _ in
                guard let acceleration = data?.acceleration else {
                    return
                }
                // Core Motion reads a watch lying face up as (0, 0, -1) g, Android as (0, 0, 1): flipped to read the
                // same on both.
                reportSensor(0, -acceleration.x, -acceleration.y, -acceleration.z)
            }
        case 1 where motion.isGyroAvailable:
            motion.gyroUpdateInterval = interval
            motion.startGyroUpdates(to: queue) { data, _ in
                guard let rate = data?.rotationRate else {
                    return
                }
                reportSensor(1, rate.x, rate.y, rate.z)
            }
        case 1, 5, 8:
            startDeviceMotion(kind, interval: interval)
        case 2:
            motion.magnetometerUpdateInterval = interval
            motion.startMagnetometerUpdates(to: queue) { data, _ in
                guard let field = data?.magneticField else {
                    return
                }
                reportSensor(2, field.x, field.y, field.z)
            }
        case 3:
            #if WATCHIOUS_LOCATION
            DispatchQueue.main.async {
                self.headingManager.startUpdatingHeading()
            }
            #else
            return 2
            #endif
        case 4:
            #if WATCHIOUS_MOTION_DATA
            barometer.startRelativeAltitudeUpdates(to: queue) { data, _ in
                guard let pressure = data?.pressure else {
                    return
                }
                // Kilopascals.
                reportSensor(4, pressure.doubleValue * 10)
            }
            #else
            return 2
            #endif
        case 6:
            #if WATCHIOUS_MOTION_DATA
            // Since now, whenever something changes.
            pedometer.startUpdates(from: Date()) { data, error in
                guard let data else {
                    if let error {
                        hostLog.error("The pedometer stopped: \(error.localizedDescription, privacy: .public)")
                    }
                    return
                }
                reportSensor(
                    6, data.numberOfSteps.doubleValue, number(data.distance), number(data.floorsAscended), number(data.floorsDescended),
                    number(data.currentCadence), number(data.currentPace), number(data.averageActivePace))
            }
            #else
            return 2
            #endif
        case 7:
            #if WATCHIOUS_MOTION_DATA
            startAltimeter()
            #else
            return 2
            #endif
        default:
            break
        }
        return 0
    }

    // Core Motion asks for Motion & Fitness on the first query: a query for the last minute's steps shows the question
    // and completes once the user has answered.
    func requestPedometerAccess(_ completion: @escaping @Sendable () -> Void) {
        #if WATCHIOUS_MOTION_DATA
        let now = Date()
        pedometer.queryPedometerData(from: now.addingTimeInterval(-60), to: now) { _, _ in completion() }
        #endif
    }

    // A bit for each PedometerMetric in C#: steps, distance, floors, cadence and speed.
    func pedometerMetrics() -> Int32 {
        #if WATCHIOUS_MOTION_DATA
        let isAvailable = [
            CMPedometer.isStepCountingAvailable(), CMPedometer.isDistanceAvailable(), CMPedometer.isFloorCountingAvailable(),
            CMPedometer.isCadenceAvailable(), CMPedometer.isPaceAvailable(),
        ]
        return isAvailable.enumerated().reduce(0) { $1.element ? $0 | 1 << Int32($1.offset) : $0 }
        #else
        return 0
        #endif
    }

    // CMAuthorizationStatus; -1 when the host was built without the pedometer.
    func pedometerAuthorization() -> Int32 {
        #if WATCHIOUS_MOTION_DATA
        Int32(CMPedometer.authorizationStatus().rawValue)
        #else
        -1
        #endif
    }

    func stop(_ kind: Int32) {
        switch kind {
        case 0:
            motion.stopAccelerometerUpdates()
        case 1 where motion.isGyroAvailable:
            motion.stopGyroUpdates()
        case 1, 5, 8:
            stopDeviceMotion(kind)
        case 2:
            motion.stopMagnetometerUpdates()
        case 3:
            #if WATCHIOUS_LOCATION
            DispatchQueue.main.async {
                self.headingManager.stopUpdatingHeading()
            }
            #endif
        case 4:
            #if WATCHIOUS_MOTION_DATA
            barometer.stopRelativeAltitudeUpdates()
            #endif
        case 6:
            #if WATCHIOUS_MOTION_DATA
            pedometer.stopUpdates()
            #endif
        case 7:
            #if WATCHIOUS_MOTION_DATA
            altimeter.stopRelativeAltitudeUpdates()
            altimeter.stopAbsoluteAltitudeUpdates()
            #endif
        default:
            break
        }
    }

    #if WATCHIOUS_MOTION_DATA
    // The height above sea level comes on its own, and not on every watch.
    private func startAltimeter() {
        queue.addOperation {
            self.relativeAltitude = nil
            self.absoluteAltitude = nil
        }
        altimeter.startRelativeAltitudeUpdates(to: queue) { [weak self] data, error in
            guard let self, let data else {
                if let error {
                    hostLog.error("The altimeter stopped: \(error.localizedDescription, privacy: .public)")
                }
                return
            }
            self.relativeAltitude = data.relativeAltitude.doubleValue
            self.reportAltitude()
        }
        guard CMAltimeter.isAbsoluteAltitudeAvailable() else {
            return
        }
        altimeter.startAbsoluteAltitudeUpdates(to: queue) { [weak self] data, error in
            guard let self, let data else {
                if let error {
                    hostLog.warning("The altimeter doesn't know the height above sea level: \(error.localizedDescription, privacy: .public)")
                }
                return
            }
            self.absoluteAltitude = data
            self.reportAltitude()
        }
    }

    private func reportAltitude() {
        guard let relativeAltitude else {
            return
        }
        reportSensor(7, relativeAltitude, absoluteAltitude?.altitude ?? .nan, absoluteAltitude?.accuracy ?? .nan)
    }
    #endif

    private func startDeviceMotion(_ kind: Int32, interval: Double) {
        lock.lock()
        deviceMotionIntervals[kind] = interval
        let fastest = deviceMotionIntervals.values.min() ?? interval
        lock.unlock()
        motion.deviceMotionUpdateInterval = fastest
        guard !motion.isDeviceMotionActive else {
            return
        }
        motion.startDeviceMotionUpdates(to: queue) { [weak self] data, _ in
            guard let self, let data else {
                return
            }
            self.lock.lock()
            let kinds = Set(self.deviceMotionIntervals.keys)
            self.lock.unlock()
            if kinds.contains(1) {
                reportSensor(1, data.rotationRate.x, data.rotationRate.y, data.rotationRate.z)
            }
            if kinds.contains(5) {
                let quaternion = data.attitude.quaternion
                reportSensor(5, quaternion.x, quaternion.y, quaternion.z, quaternion.w)
            }
            if kinds.contains(8) {
                // Flipped, as the accelerometer's.
                let (gravity, user) = (data.gravity, data.userAcceleration)
                reportSensor(8, -gravity.x, -gravity.y, -gravity.z, -user.x, -user.y, -user.z)
            }
        }
    }

    private func stopDeviceMotion(_ kind: Int32) {
        lock.lock()
        deviceMotionIntervals[kind] = nil
        let isEmpty = deviceMotionIntervals.isEmpty
        lock.unlock()
        if isEmpty {
            motion.stopDeviceMotionUpdates()
        }
    }
}

#if WATCHIOUS_LOCATION
extension WatchiousSensors: CLLocationManagerDelegate {
    func locationManager(_ manager: CLLocationManager, didUpdateHeading newHeading: CLHeading) {
        reportSensor(3, newHeading.magneticHeading)
    }
}
#endif

private func number(_ value: NSNumber?) -> Double {
    value?.doubleValue ?? .nan
}

func reportSensor(_ kind: Int32, _ values: Double...) {
    values.withUnsafeBufferPointer { numbers in
        if let first = numbers.baseAddress {
            WatchiousEssentialsCallbacks.shared.sensor?(kind, first, Int32(numbers.count))
        }
    }
}

// 1 when this watch has it, 0 when not, 2 when the host was built without it.
@_cdecl("watchious_sensor_is_supported")
public func watchiousSensorIsSupported(_ kind: Int32) -> Int32 {
    WatchiousSensors.shared.support(kind)
}

@_cdecl("watchious_sensor_start")
public func watchiousSensorStart(_ kind: Int32, _ interval: Double) -> Int32 {
    WatchiousSensors.shared.start(kind, interval: interval)
}

@_cdecl("watchious_pedometer_metrics")
public func watchiousPedometerMetrics() -> Int32 {
    WatchiousSensors.shared.pedometerMetrics()
}

@_cdecl("watchious_sensor_stop")
public func watchiousSensorStop(_ kind: Int32) {
    WatchiousSensors.shared.stop(kind)
}
