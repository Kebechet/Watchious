import Foundation
import HealthKit
import os

// HealthKit workouts for Watchious.Health (watchOS/HealthKitBackend.cs): an HKWorkoutSession with an
// HKLiveWorkoutBuilder, whose statistics go to C# as they arrive.

public typealias WatchiousHeartRateCallback = @convention(c) (Double, Double) -> Void
// The numbers of Watchious.Health.WorkoutMetric with their values, and how many there are.
public typealias WatchiousMetricsCallback = @convention(c) (UnsafePointer<Int32>, UnsafePointer<Double>, Int32) -> Void
// The token, the result, and an error's text. The result of an error is its HKError code, or -1 for one that isn't HealthKit's.
public typealias WatchiousHealthCompletionCallback = @convention(c) (Int64, Int32, UnsafePointer<CChar>?) -> Void
// Whether it is paused, and since when.
public typealias WatchiousWorkoutStateCallback = @convention(c) (Int32, Double) -> Void
// The number of a Watchious.Health.WorkoutEndReason, and when.
public typealias WatchiousWorkoutEndedCallback = @convention(c) (Int32, Double) -> Void

// Watchious.Health.WorkoutMetric, but for the heart rate, which has a callback of its own.
enum WorkoutMetric: Int32, CaseIterable {
    case energyBurned = 1
    case distance = 2

    func value(_ statistics: (HKQuantityType) -> HKStatistics?) -> Double? {
        switch self {
        case .energyBurned:
            statistics(HKQuantityType(.activeEnergyBurned))?.sumQuantity()?.doubleValue(for: .kilocalorie())
        case .distance:
            // A workout collects one kind of distance, by its activity type, and one with several sports that of each.
            distances.values.compactMap { statistics($0)?.sumQuantity()?.doubleValue(for: .meter()) }.sum
        }
    }
}

private extension [Double] {
    // Nil without any.
    var sum: Double? {
        isEmpty ? nil : reduce(0, +)
    }
}

// By HealthKitTypes's bits in HealthKitActivityTypes.cs.
private let distances: [Int32: HKQuantityType] = [
    1 << 4: HKQuantityType(.distanceWalkingRunning),
    1 << 5: HKQuantityType(.distanceCycling),
    1 << 6: HKQuantityType(.distanceSwimming),
    1 << 7: HKQuantityType(.distanceWheelchair),
    1 << 8: HKQuantityType(.distanceDownhillSnowSports),
    1 << 9: HKQuantityType(.distanceCrossCountrySkiing),
    1 << 10: HKQuantityType(.distancePaddleSports),
    1 << 11: HKQuantityType(.distanceRowing),
    1 << 12: HKQuantityType(.distanceSkatingSports)
]

// Watchious.Health.WorkoutEndReason
private enum WorkoutEndReason: Int32 {
    case otherApp = 1
    case permissionLost = 2
    case system = 3
    case failed = 4
    case phone = 6

    init(_ error: Error) {
        switch (error as? HKError)?.code {
        case .errorAnotherWorkoutSessionStarted:
            self = .otherApp
        case .errorAuthorizationDenied, .errorRequiredAuthorizationDenied:
            self = .permissionLost
        default:
            self = .failed
        }
    }
}

// HealthKitBackend.WorkoutFeatures, from WorkoutOptions.
struct WorkoutFeatures: OptionSet {
    let rawValue: Int32

    static let route = WorkoutFeatures(rawValue: 1)
    static let save = WorkoutFeatures(rawValue: 2)
    static let mirror = WorkoutFeatures(rawValue: 4)
}

final class WatchiousWorkout: NSObject, HKWorkoutSessionDelegate, HKLiveWorkoutBuilderDelegate, @unchecked Sendable {
    static let shared = WatchiousWorkout()

    let store = HKHealthStore()
    var onHeartRate: WatchiousHeartRateCallback?
    var onMetrics: WatchiousMetricsCallback?
    var onCompleted: WatchiousHealthCompletionCallback?
    var onWorkoutState: WatchiousWorkoutStateCallback?
    var onWorkoutEnded: WatchiousWorkoutEndedCallback?

    private(set) var session: HKWorkoutSession?
    private(set) var builder: HKLiveWorkoutBuilder?
    // While C# waits for the next sport to begin.
    private var pendingActivity: ((Error?) -> Void)?
    private var features: WorkoutFeatures = .save
    private var isEnding = false
    // When the last lap ended, if the app marked any.
    private var lapEnd: Date?
    // Tells its laps from the segments that anyone else adds to the workout.
    private let lapKey = "WatchiousLap"
    // Why the session failed. HealthKit tells it around the time that it says that the session ended, in either order.
    private var failure: WorkoutEndReason?
    // While C# waits for the start: HealthKit accepts one that it then refuses, so it is over when the session runs.
    private var pendingStart: (token: Int64, isCollecting: Bool, isRunning: Bool)?
    private let heartRateType = HKQuantityType(.heartRate)
    // By HealthKitTypes's bits in HealthKitActivityTypes.cs.
    private var typesByBit: [Int32: HKSampleType] {
        let others: [Int32: HKSampleType] = [
            1: heartRateType, 1 << 1: HKQuantityType(.activeEnergyBurned), 1 << 2: HKQuantityType(.stepCount), 1 << 3: HKObjectType.workoutType(),
            1 << 13: HKQuantityType(.flightsClimbed)
        ]
        return others.merging(distances) { other, _ in other }
    }
    private let beatsPerMinute = HKUnit.count().unitDivided(by: .minute())

    func complete(_ token: Int64, _ error: Error?, result: Int32 = 0) {
        guard let onCompleted else {
            return
        }
        if let error {
            let code = (error as? HKError).map { Int32($0.code.rawValue) } ?? -1
            error.localizedDescription.withCString { onCompleted(token, code, $0) }
        } else {
            onCompleted(token, result, nil)
        }
    }

    // The result is 1 when the user was asked: HealthKit asks for each type only once.
    func requestAuthorization(read readBits: Int32, share shareBits: Int32, readRecords: Int32, shareRecords: Int32, token: Int64) {
        let read = Set<HKObjectType>(types(readBits)).union(watchiousHealthRecordTypes(toRead: readRecords))
        let share = Set(types(shareBits)).union(watchiousHealthRecordTypes(toShare: shareRecords))
        store.getRequestStatusForAuthorization(toShare: share, read: read) { status, _ in
            self.store.requestAuthorization(toShare: share, read: read) { _, error in
                self.complete(token, error, result: status == .shouldRequest ? 1 : 0)
            }
        }
    }

    private func types(_ bits: Int32) -> [HKSampleType] {
        typesByBit.filter { bits & $0.key != 0 }.map { $0.value }
    }

    // To save routes. HealthKit throws for routes alone, and doesn't ask again about the workouts.
    func requestRouteAuthorization(token: Int64) {
        let types: Set<HKSampleType> = [HKObjectType.workoutType(), HKSeriesType.workoutRoute()]
        store.requestAuthorization(toShare: types, read: []) { _, error in
            self.complete(token, error)
        }
    }

    // The result is a WorkoutLocationAccess.
    func getLocationAccess(token: Int64) {
        WatchiousWorkoutRoute.shared.getAccess { self.complete(token, nil, result: $0.rawValue) }
    }

    private func createConfiguration(_ activityType: Int32, _ place: HKWorkoutSessionLocationType, _ poolLengthMeters: Double) -> HKWorkoutConfiguration {
        let configuration = HKWorkoutConfiguration()
        configuration.activityType = HKWorkoutActivityType(rawValue: UInt(activityType)) ?? .other
        configuration.locationType = place
        // HealthKit refuses a swim without its place, and one in a pool without the length.
        if configuration.activityType == .swimming {
            configuration.swimmingLocationType = poolLengthMeters > 0 ? .pool : .openWater
            if poolLengthMeters > 0 {
                configuration.lapLength = HKQuantity(unit: .meter(), doubleValue: poolLengthMeters)
            }
        }
        return configuration
    }

    // id is the workout's for C#. activityType is an HKWorkoutActivityType's raw value, and place an HKWorkoutSessionLocationType's.
    func start(id: String, activityType: Int32, place: Int32, poolLengthMeters: Double, features: WorkoutFeatures, token: Int64) {
        let configuration = createConfiguration(activityType, HKWorkoutSessionLocationType(rawValue: Int(place)) ?? .unknown, poolLengthMeters)
        do {
            let session = try HKWorkoutSession(healthStore: store, configuration: configuration)
            let builder = session.associatedWorkoutBuilder()
            builder.dataSource = HKLiveWorkoutDataSource(healthStore: store, workoutConfiguration: configuration)
            session.delegate = self
            builder.delegate = self
            self.session = session
            self.builder = builder
            self.features = features
            lapEnd = nil
            failure = nil
            pendingStart = (token, false, false)
            if features.contains(.mirror) {
                mirror(session)
            }
            // C# finds the workout in Health by it, and so does an iPhone app.
            builder.addMetadata([HKMetadataKeyExternalUUID: id]) { _, error in
                if let error {
                    hostLog.warning("Health doesn't have the workout's id: \(error.localizedDescription, privacy: .public)")
                }
            }
            let start = Date()
            session.startActivity(with: start)
            builder.beginCollection(withStart: start) { _, error in
                DispatchQueue.main.async {
                    guard self.session === session else {
                        return
                    }
                    if let error {
                        self.failStart(error)
                    } else {
                        if features.contains(.route) {
                            WatchiousWorkoutRoute.shared.start(session, features.contains(.save) ? builder : nil, self.store)
                        }
                        self.pendingStart?.isCollecting = true
                        self.completeStart()
                    }
                }
            }
        } catch {
            complete(token, error)
        }
    }

    private func completeStart() {
        if let start = pendingStart, start.isCollecting, start.isRunning {
            pendingStart = nil
            complete(start.token, nil)
        }
    }

    // C# forgets a workout that failed to start, so nothing would end this session.
    private func failStart(_ error: Error) {
        guard let start = pendingStart else {
            return
        }
        pendingStart = nil
        WatchiousWorkoutRoute.shared.stop()
        session?.end()
        builder?.discardWorkout()
        session = nil
        builder = nil
        complete(start.token, error)
    }

    // Whether a workout session runs: one started here, or one recovered after the app was relaunched.
    var hasSession: Bool {
        session != nil
    }

    // Whether what the watch measured at this time belongs to the workout that runs now.
    func isRunning(at date: Date) -> Bool {
        guard let session, session.state == .running, let startDate = session.startDate else {
            return false
        }
        return date >= startDate
    }

    // After a crash or relaunch: the workout session HealthKit still runs for this app, with its builder, which go on
    // collecting into the same workout.
    func recover(features: WorkoutFeatures, token: Int64) {
        guard session == nil else {
            complete(token, nil)
            return
        }
        store.recoverActiveWorkoutSession { recovered, error in
            DispatchQueue.main.async {
                if let recovered, self.session == nil {
                    let builder = recovered.associatedWorkoutBuilder()
                    if builder.dataSource == nil {
                        builder.dataSource = HKLiveWorkoutDataSource(healthStore: self.store, workoutConfiguration: recovered.workoutConfiguration)
                    }
                    recovered.delegate = self
                    builder.delegate = self
                    self.session = recovered
                    self.builder = builder
                    self.features = features
                    self.lapEnd = builder.workoutEvents.last { $0.metadata?[self.lapKey] != nil }?.dateInterval.end
                    self.failure = nil
                    if features.contains(.mirror) {
                        self.mirror(recovered)
                    }
                    if features.contains(.route) {
                        WatchiousWorkoutRoute.shared.start(recovered, features.contains(.save) ? builder : nil, self.store)
                    }
                    // It may have been paused or resumed while the app was gone.
                    self.reportState(recovered.state, Date())
                }
                self.complete(token, error)
            }
        }
    }

    // While the iPhone is out of reach, HealthKit tries again every five seconds, and reports no error.
    private func mirror(_ session: HKWorkoutSession) {
        session.startMirroringToCompanionDevice { _, error in
            if let error {
                hostLog.warning("The iPhone doesn't show the workout: \(error.localizedDescription, privacy: .public)")
            }
        }
    }

    func sendToPhone(_ data: Data) {
        guard let session, session.state == .running || session.state == .paused else {
            return
        }
        // HealthKit logs it when the iPhone is out of reach. The next metrics have everything in them again.
        session.sendToRemoteWorkoutSession(data: data) { _, _ in }
    }

    // completion runs on the main thread.
    func beginActivity(_ activityType: Int32, isIndoor: Bool, poolLengthMeters: Double, completion: @escaping (Error?) -> Void) {
        guard let session, !isEnding else {
            completion(HKError(.errorNoData, userInfo: [NSLocalizedDescriptionKey: "No workout runs."]))
            return
        }
        completeActivity(HKError(.unknownError, userInfo: [NSLocalizedDescriptionKey: "Another sport began in the meantime."]))
        pendingActivity = completion
        let place = isIndoor ? .indoor : session.workoutConfiguration.locationType
        session.beginNewActivity(configuration: createConfiguration(activityType, place, poolLengthMeters), date: Date(), metadata: nil)
    }

    private func completeActivity(_ error: Error?) {
        let completion = pendingActivity
        pendingActivity = nil
        completion?(error)
    }

    func workoutSession(_ workoutSession: HKWorkoutSession, didBeginActivityWith workoutConfiguration: HKWorkoutConfiguration, date: Date) {
        DispatchQueue.main.async {
            if workoutSession === self.session {
                self.completeActivity(nil)
            }
        }
    }

    func workoutBuilder(_ workoutBuilder: HKLiveWorkoutBuilder, didUpdateWorkoutZone zoneUpdate: HKLiveWorkoutZoneUpdate) {
        WatchiousAppleWorkouts.report(zoneUpdate)
    }

    func markLap(token: Int64) {
        guard let builder, !isEnding else {
            complete(token, nil)
            return
        }
        addLap(builder, Date()) { self.complete(token, $0) }
    }

    // A segment, since HealthKit's laps are all equally long, such as the ones of a pool, which it counts itself:
    // https://developer.apple.com/documentation/healthkit/hkworkouteventtype/lap
    private func addLap(_ builder: HKLiveWorkoutBuilder, _ end: Date, _ completion: @escaping (Error?) -> Void) {
        let start = min(lapEnd ?? builder.startDate ?? end, end)
        let lap = HKWorkoutEvent(type: .segment, dateInterval: DateInterval(start: start, end: end), metadata: [lapKey: true])
        builder.addWorkoutEvents([lap]) { _, error in
            DispatchQueue.main.async {
                if error == nil {
                    self.lapEnd = end
                }
                completion(error)
            }
        }
    }

    func pause() {
        session?.pause()
    }

    func resume() {
        session?.resume()
    }

    func end(token: Int64) {
        guard let session, let builder else {
            complete(token, nil)
            return
        }
        isEnding = true
        WatchiousWorkoutRoute.shared.stop()
        session.end()
        finish(builder, Date()) { self.complete(token, $0) }
    }

    // completion runs on the main thread. The last lap ends with the workout.
    private func finish(_ builder: HKLiveWorkoutBuilder, _ date: Date, _ completion: @escaping (Error?) -> Void) {
        guard lapEnd != nil else {
            endCollection(builder, date, completion)
            return
        }
        addLap(builder, date) { error in
            if let error {
                hostLog.warning("Health doesn't have the workout's last lap: \(error.localizedDescription, privacy: .public)")
            }
            self.endCollection(builder, date, completion)
        }
    }

    private func endCollection(_ builder: HKLiveWorkoutBuilder, _ date: Date, _ completion: @escaping (Error?) -> Void) {
        builder.endCollection(withEnd: date) { _, endError in
            let finished: (HKWorkout?, Error?) -> Void = { workout, error in
                DispatchQueue.main.async {
                    self.reportMetrics(workout)
                    self.session = nil
                    self.builder = nil
                    self.isEnding = false
                    self.completeActivity(HKError(.unknownError, userInfo: [NSLocalizedDescriptionKey: "The workout ended."]))
                    completion(endError ?? error)
                }
            }
            if self.features.contains(.save) {
                builder.finishWorkout(completion: finished)
            } else {
                builder.discardWorkout()
                finished(nil, nil)
            }
        }
    }

    func workoutBuilder(_ workoutBuilder: HKLiveWorkoutBuilder, didCollectDataOf collectedTypes: Set<HKSampleType>) {
        if collectedTypes.contains(heartRateType),
           let statistics = workoutBuilder.statistics(for: heartRateType),
           let quantity = statistics.mostRecentQuantity() {
            let date = statistics.mostRecentQuantityDateInterval()?.end ?? Date()
            onHeartRate?(quantity.doubleValue(for: beatsPerMinute), date.timeIntervalSince1970)
        }
        reportMetrics(workoutBuilder.statistics)
    }

    // The totals of the finished workout, which has a little more than the builder gave until then.
    private func reportMetrics(_ workout: HKWorkout?) {
        if let workout {
            reportMetrics(workout.statistics)
        }
    }

    private func reportMetrics(_ statistics: (HKQuantityType) -> HKStatistics?) {
        let measured = WorkoutMetric.allCases.compactMap { metric in metric.value(statistics).map { (metric.rawValue, $0) } }
        onMetrics?(measured.map { $0.0 }, measured.map { $0.1 }, Int32(measured.count))
    }

    func workoutBuilderDidCollectEvent(_ workoutBuilder: HKLiveWorkoutBuilder) {
    }

    func workoutSession(
        _ workoutSession: HKWorkoutSession,
        didChangeTo toState: HKWorkoutSessionState,
        from fromState: HKWorkoutSessionState,
        date: Date
    ) {
        DispatchQueue.main.async {
            guard workoutSession === self.session else {
                return
            }
            if self.pendingStart != nil {
                if toState == .running {
                    self.pendingStart?.isRunning = true
                    self.completeStart()
                } else if toState == .ended {
                    // For the error, which may come after this.
                    DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
                        if workoutSession === self.session {
                            self.failStart(HKError(.unknownError))
                        }
                    }
                }
            } else if toState == .stopped {
                // This app never stops a session before it ends it, so the iPhone that mirrors it did.
                self.failure = .phone
                self.endedOnItsOwn(workoutSession, date)
            } else if toState == .ended {
                self.endedOnItsOwn(workoutSession, date)
            } else {
                self.reportState(toState, date)
            }
        }
    }

    func workoutSession(_ workoutSession: HKWorkoutSession, didFailWithError error: Error) {
        hostLog.error("The workout session failed: \(error.localizedDescription, privacy: .public)")
        DispatchQueue.main.async {
            guard workoutSession === self.session else {
                return
            }
            if self.pendingStart != nil {
                self.failStart(error)
                return
            }
            self.failure = WorkoutEndReason(error)
            self.completeActivity(error)
            // HealthKit also tells that the session ended, and when. This is for a session that it leaves as it is.
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) {
                self.endedOnItsOwn(workoutSession, Date())
            }
        }
    }

    // The user pressed both buttons, which Apple leaves to the app to answer:
    // https://developer.apple.com/documentation/healthkit/hkworkouteventtype/pauseorresumerequest
    func workoutSession(_ workoutSession: HKWorkoutSession, didGenerate event: HKWorkoutEvent) {
        guard event.type == .pauseOrResumeRequest else {
            return
        }
        if workoutSession.state == .paused {
            workoutSession.resume()
        } else {
            workoutSession.pause()
        }
    }

    private func reportState(_ state: HKWorkoutSessionState, _ date: Date) {
        if state == .paused || state == .running {
            onWorkoutState?(state == .paused ? 1 : 0, date.timeIntervalSince1970)
        }
    }

    // HealthKit ended the workout without end(token:): another app's workout took over, or the session failed. What
    // was collected is saved as in end(token:), and C# learns that the workout is over.
    private func endedOnItsOwn(_ workoutSession: HKWorkoutSession, _ date: Date) {
        guard workoutSession === session, !isEnding, let builder else {
            return
        }
        isEnding = true
        WatchiousWorkoutRoute.shared.stop()
        if workoutSession.state != .ended {
            workoutSession.end()
        }
        finish(builder, date) { _ in
            let reason = self.failure ?? .system
            self.onWorkoutEnded?(reason.rawValue, date.timeIntervalSince1970)
        }
    }
}

@_cdecl("watchious_health_set_callbacks")
public func watchiousHealthSetCallbacks(
    _ onHeartRate: WatchiousHeartRateCallback,
    _ onMetrics: WatchiousMetricsCallback,
    _ onLocations: WatchiousLocationsCallback,
    _ onCompleted: WatchiousHealthCompletionCallback,
    _ onWorkoutState: WatchiousWorkoutStateCallback,
    _ onWorkoutEnded: WatchiousWorkoutEndedCallback
) {
    WatchiousWorkout.shared.onHeartRate = onHeartRate
    WatchiousWorkout.shared.onMetrics = onMetrics
    WatchiousWorkoutRoute.shared.onLocations = onLocations
    WatchiousWorkout.shared.onCompleted = onCompleted
    WatchiousWorkout.shared.onWorkoutState = onWorkoutState
    WatchiousWorkout.shared.onWorkoutEnded = onWorkoutEnded
}

// Whether the user lets the app save workouts, an HKAuthorizationStatus: HealthKit tells this, unlike whether it may read.
@_cdecl("watchious_health_workout_sharing_status")
public func watchiousHealthWorkoutSharingStatus() -> Int32 {
    Int32(WatchiousWorkout.shared.store.authorizationStatus(for: HKObjectType.workoutType()).rawValue)
}

// The watch app's bundle identifier for WorkoutDto.DataOrigin. The caller frees the copy.
@_cdecl("watchious_health_bundle_identifier")
public func watchiousHealthBundleIdentifier() -> UnsafeMutablePointer<CChar>? {
    guard let identifier = Bundle.main.bundleIdentifier else {
        return nil
    }
    return strdup(identifier)
}

@_cdecl("watchious_health_is_available")
public func watchiousHealthIsAvailable() -> Int32 {
    HKHealthStore.isHealthDataAvailable() ? 1 : 0
}

@_cdecl("watchious_health_request_authorization")
public func watchiousHealthRequestAuthorization(_ read: Int32, _ share: Int32, _ readRecords: Int32, _ shareRecords: Int32, _ token: Int64) {
    WatchiousWorkout.shared.requestAuthorization(
        read: read, share: share, readRecords: readRecords, shareRecords: shareRecords, token: token)
}

@_cdecl("watchious_health_request_route_authorization")
public func watchiousHealthRequestRouteAuthorization(_ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.requestRouteAuthorization(token: token)
    }
}

@_cdecl("watchious_health_get_location_access")
public func watchiousHealthGetLocationAccess(_ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.getLocationAccess(token: token)
    }
}

@_cdecl("watchious_health_start_workout")
public func watchiousHealthStartWorkout(
    _ id: UnsafePointer<CChar>,
    _ activityType: Int32,
    _ place: Int32,
    _ poolLengthMeters: Double,
    _ features: Int32,
    _ token: Int64
) {
    let id = String(cString: id)
    DispatchQueue.main.async {
        WatchiousWorkout.shared.start(
            id: id,
            activityType: activityType,
            place: place,
            poolLengthMeters: poolLengthMeters,
            features: WorkoutFeatures(rawValue: features),
            token: token)
    }
}

@_cdecl("watchious_health_mark_lap")
public func watchiousHealthMarkLap(_ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.markLap(token: token)
    }
}

@_cdecl("watchious_health_pause_workout")
public func watchiousHealthPauseWorkout() {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.pause()
    }
}

@_cdecl("watchious_health_resume_workout")
public func watchiousHealthResumeWorkout() {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.resume()
    }
}

@_cdecl("watchious_health_recover_workout")
public func watchiousHealthRecoverWorkout(_ features: Int32, _ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.recover(features: WorkoutFeatures(rawValue: features), token: token)
    }
}

@_cdecl("watchious_health_send_to_phone")
public func watchiousHealthSendToPhone(_ bytes: UnsafePointer<UInt8>, _ count: Int32) {
    let data = Data(bytes: bytes, count: Int(count))
    DispatchQueue.main.async {
        WatchiousWorkout.shared.sendToPhone(data)
    }
}

// Read after watchious_health_recover_workout completed, which sets it on the main queue.
@_cdecl("watchious_health_has_workout")
public func watchiousHealthHasWorkout() -> Int32 {
    WatchiousWorkout.shared.hasSession ? 1 : 0
}

@_cdecl("watchious_health_end_workout")
public func watchiousHealthEndWorkout(_ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.end(token: token)
    }
}
