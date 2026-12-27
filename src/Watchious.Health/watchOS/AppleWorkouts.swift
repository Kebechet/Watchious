import Foundation
import HealthKit

// A workout's sports, heart rate zones and effort score for Watchious.Health (watchOS/HealthKitAppleWorkouts.cs).

// The zone's place in the list, its lowest and its highest heart rate (NaN without one), and the seconds in it.
public typealias WatchiousZoneCallback = @convention(c) (Int32, Double, Double, Double) -> Void

private let heartRate = HKQuantityType(.heartRate)
private let beatsPerMinute = HKUnit.count().unitDivided(by: .minute())
private let effortScore = HKQuantityType(.workoutEffortScore)

// Watchious.Health.HeartRateZoneRecord
private struct HeartRateZone: Encodable {
    let minimum: Double?
    let maximum: Double?
    let seconds: Double

    init(_ zone: HKWorkoutZone, _ seconds: Double) {
        minimum = zone.minimum?.doubleValue(for: beatsPerMinute)
        maximum = zone.maximum?.doubleValue(for: beatsPerMinute)
        self.seconds = seconds
    }

    static func from(_ group: HKWorkoutZoneGroup?) -> [HeartRateZone] {
        (group?.zoneDurations ?? []).map { HeartRateZone($0.zone, $0.duration) }
    }
}

// Watchious.Health.WorkoutActivityRecord. The times are seconds since 1970.
private struct WorkoutActivity: Encodable {
    let type: UInt
    let isIndoor: Bool
    let start: Double
    let end: Double?
    let duration: Double
    let distance: Double?
    let energy: Double?
    let averageHeartRate: Double?
    let maxHeartRate: Double?
    let minHeartRate: Double?

    init(
        _ configuration: HKWorkoutConfiguration,
        _ start: Date,
        _ end: Date?,
        _ duration: TimeInterval,
        _ statistics: (HKQuantityType) -> HKStatistics?
    ) {
        type = configuration.activityType.rawValue
        isIndoor = configuration.locationType == .indoor
        self.start = start.timeIntervalSince1970
        self.end = end?.timeIntervalSince1970
        self.duration = duration
        distance = WorkoutMetric.distance.value(statistics)
        energy = WorkoutMetric.energyBurned.value(statistics)
        let heartRates = statistics(heartRate)
        averageHeartRate = heartRates?.averageQuantity()?.doubleValue(for: beatsPerMinute)
        maxHeartRate = heartRates?.maximumQuantity()?.doubleValue(for: beatsPerMinute)
        minHeartRate = heartRates?.minimumQuantity()?.doubleValue(for: beatsPerMinute)
    }

    init(_ activity: HKWorkoutActivity) {
        self.init(activity.workoutConfiguration, activity.startDate, activity.endDate, activity.duration, activity.statistics)
    }
}

// Watchious.Health.AppleWorkoutRecord
private struct AppleWorkout: Encodable {
    let activities: [WorkoutActivity]
    let heartRateZones: [HeartRateZone]
    var effortScore: Double?
    var probe: String?
}

enum WatchiousAppleWorkouts {
    // C# sets it before a workout starts.
    nonisolated(unsafe) static var onZone: WatchiousZoneCallback?

    private static var store: HKHealthStore { WatchiousWorkout.shared.store }

    nonisolated(unsafe) static var updates = 0

    static func report(_ update: HKLiveWorkoutZoneUpdate) {
        updates += 1
        guard let group = update.zoneGroup, group.configuration.quantityType == heartRate, let current = update.currentZoneDuration,
              let place = group.zoneDurations.firstIndex(where: { $0.zone.index == current.zone.index }) else {
            return
        }
        let zone = HeartRateZone(current.zone, current.duration)
        onZone?(Int32(place), zone.minimum ?? .nan, zone.maximum ?? .nan, zone.seconds)
    }

    // On the main thread, as the session.
    static func getRunning(_ token: Int64) {
        guard let session = WatchiousWorkout.shared.session, let builder = WatchiousWorkout.shared.builder else {
            WatchiousHealthAnswers.answer(token, [AppleWorkout](), nil)
            return
        }
        let activities = builder.workoutActivities.map { WorkoutActivity($0) }
        // HealthKit has none until the app begins one, and adds the workout's own at its end.
        let own = WorkoutActivity(
            session.workoutConfiguration, builder.startDate ?? session.startDate ?? Date(), nil, builder.elapsedTime, builder.statistics)
        let workout = AppleWorkout(
            activities: activities.isEmpty ? [own] : activities, heartRateZones: HeartRateZone.from(builder.zoneGroup(for: heartRate)))
        var probed = workout
        let types = (builder.dataSource?.typesToCollect ?? []).map { $0.identifier.replacingOccurrences(of: "HKQuantityTypeIdentifier", with: "") }.sorted()
        let sports = builder.workoutActivities.map { "\($0.workoutConfiguration.activityType.rawValue) \($0.startDate.timeIntervalSince(builder.startDate ?? .now)) \($0.endDate == nil)" }
        let group = builder.zoneGroup(for: heartRate)
        probed.probe = "types \(types) sports \(sports) current \(String(describing: builder.currentWorkoutActivity?.workoutConfiguration.activityType.rawValue)) "
            + "session \(session.state.rawValue) source \(String(describing: group?.configuration.source)) index \(group?.zoneDurations.map(\.zone.index) ?? []) "
            + "updates \(updates) elapsed \(builder.elapsedTime) metadata \(builder.metadata) laps \(builder.workoutEvents.map { "\($0.type.rawValue) \($0.dateInterval.duration)" })"
        WatchiousHealthAnswers.answer(token, [probed], nil)
    }

    static func getSaved(_ id: String, _ token: Int64) {
        WatchiousHealthAnswers.answer(token) {
            guard let workout = try await find(id) else {
                return [AppleWorkout]()
            }
            let efforts = try await getEffort(workout)
            let all = try? await HKSampleQueryDescriptor(predicates: [.quantitySample(type: effortScore)], sortDescriptors: [SortDescriptor(\.endDate)]).result(for: store)
            return [AppleWorkout(
                activities: workout.workoutActivities.map { WorkoutActivity($0) },
                heartRateZones: HeartRateZone.from(workout.zoneGroup(for: heartRate)),
                effortScore: efforts.last?.quantity.doubleValue(for: .appleEffortScore()),
                probe: "metadata \(String(describing: workout.metadata)) efforts \(efforts.map { "\($0.quantity) \($0.sourceRevision.source == .default())" }) all \(all?.count ?? -1) "
                    + "sports \(workout.workoutActivities.map { "\($0.workoutConfiguration.activityType.rawValue) \($0.startDate.timeIntervalSince(workout.startDate)) \($0.duration)" }) duration \(workout.duration) events \((workout.workoutEvents ?? []).map { "\($0.type.rawValue) \($0.dateInterval.duration)" })")]
        }
    }

    static func getZones(_ token: Int64) {
        WatchiousHealthAnswers.answer(token) {
            try await store.preferredWorkoutZoneConfiguration(for: heartRate)?.zones.map { HeartRateZone($0, 0) } ?? []
        }
    }

    // Returns the score's id. Another score of the app for the workout goes.
    static func saveEffort(_ score: Double, _ id: String) async throws -> String {
        guard let workout = try await find(id) else {
            throw HKError(.errorNoData, userInfo: [NSLocalizedDescriptionKey: "Health has no workout \(id) of this app."])
        }
        let earlier = try await getEffort(workout).filter { $0.sourceRevision.source == .default() }
        let sample = HKQuantitySample(
            type: effortScore,
            quantity: HKQuantity(unit: .appleEffortScore(), doubleValue: score),
            start: workout.startDate,
            end: workout.endDate)
        _ = try await store.relateWorkoutEffortSample(sample, with: workout, activity: nil)
        if !earlier.isEmpty {
            try await store.delete(earlier)
        }
        return sample.uuid.uuidString
    }

    private static func find(_ id: String) async throws -> HKWorkout? {
        let predicate = HKQuery.predicateForObjects(withMetadataKey: HKMetadataKeyExternalUUID, allowedValues: [id])
        let query = HKSampleQueryDescriptor(predicates: [.workout(predicate)], sortDescriptors: [], limit: 1)
        return try await query.result(for: store).first
    }

    // Those that the app may see. Without having asked for any, HealthKit tells an error instead.
    private static func getEffort(_ workout: HKWorkout) async throws -> [HKQuantitySample] {
        let predicate = HKQuery.predicateForWorkoutEffortSamplesRelated(workout: workout, activity: nil)
        let query = HKSampleQueryDescriptor(
            predicates: [.quantitySample(type: effortScore, predicate: predicate)], sortDescriptors: [SortDescriptor(\.endDate)])
        do {
            return try await query.result(for: store)
        } catch let error as HKError where error.code == .errorAuthorizationNotDetermined {
            return []
        }
    }
}

@_cdecl("watchious_health_set_zone_callback")
public func watchiousHealthSetZoneCallback(_ onZone: WatchiousZoneCallback) {
    WatchiousAppleWorkouts.onZone = onZone
}

// activityType is an HKWorkoutActivityType's raw value, and poolLengthMeters 0 for anything but a swim in a pool.
@_cdecl("watchious_health_begin_activity")
public func watchiousHealthBeginActivity(_ activityType: Int32, _ isIndoor: Int32, _ poolLengthMeters: Double, _ token: Int64) {
    DispatchQueue.main.async {
        WatchiousWorkout.shared.beginActivity(activityType, isIndoor: isIndoor != 0, poolLengthMeters: poolLengthMeters) {
            WatchiousHealthAnswers.answer(token, [String](), $0)
        }
    }
}

// Of the running workout without an id.
@_cdecl("watchious_health_get_workout_details")
public func watchiousHealthGetWorkoutDetails(_ id: UnsafePointer<CChar>?, _ token: Int64) {
    if let id {
        WatchiousAppleWorkouts.getSaved(String(cString: id), token)
        return
    }
    DispatchQueue.main.async {
        WatchiousAppleWorkouts.getRunning(token)
    }
}

@_cdecl("watchious_health_get_heart_rate_zones")
public func watchiousHealthGetHeartRateZones(_ token: Int64) {
    WatchiousAppleWorkouts.getZones(token)
}
