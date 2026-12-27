import Foundation
import HealthKit
import WorkoutKit

// Plans for the watch's own Workout app, which watchOS/WorkoutKitPlans.cs sends and gets as JSON.

// Watchious.Health.WorkoutPlanRecord
private struct PlanRecord: Codable {
    enum Kind: String, Codable {
        case custom = "Custom"
        case singleGoal = "SingleGoal"
        case pacer = "Pacer"
        case swimBikeRun = "SwimBikeRun"
    }

    let id: UUID
    let kind: Kind
    var sport: SportRecord?
    var name: String?
    var warmUp: StepRecord?
    var blocks: [BlockRecord]?
    var coolDown: StepRecord?
    var goal: GoalRecord?
    var distance: Double?
    var seconds: Double?
    var sports: [SportRecord]?
}

private struct SportRecord: Codable {
    let type: UInt
    var isIndoor: Bool?
    var isPool: Bool?
}

private struct BlockRecord: Codable {
    let steps: [StepRecord]
    let `repeat`: Int
}

private struct StepRecord: Codable {
    let isRecovery: Bool
    var goal: GoalRecord?
    var alert: AlertRecord?
    var name: String?
}

private struct GoalRecord: Codable {
    enum Kind: String, Codable {
        case distance = "Distance"
        case energyBurned = "EnergyBurned"
        case time = "Time"
    }

    let kind: Kind
    let value: Double
}

private struct AlertRecord: Codable {
    enum Kind: String, Codable {
        case heartRate = "HeartRate"
        case heartRateZone = "HeartRateZone"
        case cadence = "Cadence"
        case power = "Power"
        case powerZone = "PowerZone"
        case speed = "Speed"
    }

    let kind: Kind
    let minimum: Double
    let maximum: Double
    let isAverage: Bool
}

// Watchious.Health.ScheduledWorkoutPlanRecord
private struct ScheduledPlanRecord: Codable {
    let plan: PlanRecord
    let date: [Int]
    let isComplete: Bool
}

// C# makes a NotSupportedException of it.
struct WatchiousUnsupportedPlan: LocalizedError {
    let errorDescription: String?

    init(_ description: String) {
        errorDescription = description
    }
}

private struct PlanFailure: LocalizedError {
    let errorDescription: String?
}

// From C# to WorkoutKit. WorkoutKit's own types end the app for what the Workout app doesn't take, so each is asked first.
extension PlanRecord {
    func createPlan() throws -> WorkoutPlan {
        switch kind {
        case .custom: WorkoutPlan(.custom(try createCustom()), id: id)
        case .singleGoal: WorkoutPlan(.goal(try createSingleGoal()), id: id)
        case .pacer: WorkoutPlan(.pacer(try createPacer()), id: id)
        case .swimBikeRun: WorkoutPlan(.swimBikeRun(try createSwimBikeRun()), id: id)
        }
    }

    private var activity: HKWorkoutActivityType { sport?.activity ?? .other }

    private var location: HKWorkoutSessionLocationType { sport?.location ?? .unknown }

    private func createCustom() throws -> CustomWorkout {
        guard CustomWorkout.supportsActivity(activity) else {
            throw WatchiousUnsupportedPlan("The Workout app takes no custom plan for this activity.")
        }
        return CustomWorkout(
            activity: activity,
            location: location,
            displayName: name,
            warmup: try warmUp.map(createStep),
            blocks: try (blocks ?? []).map { block in
                IntervalBlock(
                    steps: try block.steps.map { IntervalStep($0.isRecovery ? .recovery : .work, step: try createStep($0)) },
                    iterations: block.repeat)
            },
            cooldown: try coolDown.map(createStep))
    }

    private func createStep(_ step: StepRecord) throws -> WorkoutStep {
        let goal = step.goal?.goal ?? .open
        guard CustomWorkout.supportsGoal(goal, activity: activity, location: location) else {
            throw WatchiousUnsupportedPlan("A step of a custom plan for this activity can't have the goal \(step.goal?.kind.rawValue ?? "none").")
        }
        let alert = step.alert?.alert
        if let alert, !CustomWorkout.supportsAlert(alert, activity: activity, location: location) {
            throw WatchiousUnsupportedPlan("A step of a custom plan for this activity can't have the alert \(step.alert?.kind.rawValue ?? "").")
        }
        return WorkoutStep(goal: goal, alert: alert, displayName: step.name)
    }

    private func createSingleGoal() throws -> SingleGoalWorkout {
        let goal = goal?.goal ?? .open
        guard SingleGoalWorkout.supportsActivity(activity) else {
            throw WatchiousUnsupportedPlan("The Workout app takes no plan with a goal for this activity.")
        }
        guard SingleGoalWorkout.supportsGoal(goal, activity: activity, location: location) else {
            throw WatchiousUnsupportedPlan("A plan for this activity can't have the goal \(self.goal?.kind.rawValue ?? "none").")
        }
        return SingleGoalWorkout(activity: activity, location: location, swimmingLocation: sport?.swimmingLocation ?? .unknown, goal: goal)
    }

    private func createPacer() throws -> PacerWorkout {
        guard PacerWorkout.supportsActivity(activity) else {
            throw WatchiousUnsupportedPlan("The Workout app has no pacer for this activity.")
        }
        return PacerWorkout(
            activity: activity,
            location: location,
            distance: Measurement(value: distance ?? 0, unit: .meters),
            time: Measurement(value: seconds ?? 0, unit: .seconds))
    }

    private func createSwimBikeRun() throws -> SwimBikeRunWorkout {
        let activities: [SwimBikeRunWorkout.Activity] = try (sports ?? []).map {
            switch $0.activity {
            case .swimming: .swimming($0.swimmingLocation)
            case .cycling: .cycling($0.location)
            case .running: .running($0.location)
            default: throw WatchiousUnsupportedPlan("A plan for several sports has only swimming, cycling and running.")
            }
        }
        guard SwimBikeRunWorkout.supportsActivityOrdering(activities) else {
            throw WatchiousUnsupportedPlan("The Workout app doesn't take the sports in this order.")
        }
        return SwimBikeRunWorkout(activities: activities, displayName: name)
    }
}

extension SportRecord {
    var activity: HKWorkoutActivityType { HKWorkoutActivityType(rawValue: type) ?? .other }

    var location: HKWorkoutSessionLocationType { isIndoor.map { $0 ? .indoor : .outdoor } ?? .unknown }

    var swimmingLocation: HKWorkoutSwimmingLocationType { isPool.map { $0 ? .pool : .openWater } ?? .unknown }

    init(_ activity: HKWorkoutActivityType, _ location: HKWorkoutSessionLocationType, _ swimmingLocation: HKWorkoutSwimmingLocationType = .unknown) {
        type = activity.rawValue
        isIndoor = location == .unknown ? nil : location == .indoor
        isPool = swimmingLocation == .unknown ? nil : swimmingLocation == .pool
    }
}

extension GoalRecord {
    var goal: WorkoutGoal {
        switch kind {
        case .distance: .distance(value, .meters)
        case .energyBurned: .energy(value, .kilocalories)
        case .time: .time(value, .seconds)
        }
    }

    init?(_ goal: WorkoutGoal) {
        switch goal {
        case let .distance(value, unit): self.init(kind: .distance, value: Measurement(value: value, unit: unit).converted(to: .meters).value)
        case let .energy(value, unit): self.init(kind: .energyBurned, value: Measurement(value: value, unit: unit).converted(to: .kilocalories).value)
        case let .time(value, unit): self.init(kind: .time, value: Measurement(value: value, unit: unit).converted(to: .seconds).value)
        // Only the app's iPhone app can have made it.
        case let .poolSwimDistanceWithTime(distance, _): self.init(kind: .distance, value: distance.converted(to: .meters).value)
        default: return nil
        }
    }
}

extension AlertRecord {
    private static var perMinute: UnitFrequency { WorkoutAlertMetric.countPerMinute }

    // One value is WorkoutKit's threshold, which a heart rate doesn't have.
    var alert: any WorkoutAlert {
        let isTarget = minimum == maximum
        let metric: WorkoutAlertMetric = isAverage ? .average : .current
        switch kind {
        case .heartRate: return HeartRateRangeAlert.heartRate(minimum...maximum)
        case .heartRateZone: return HeartRateZoneAlert(zone: Int(minimum))
        case .cadence: return isTarget ? CadenceThresholdAlert.cadence(minimum) : CadenceRangeAlert.cadence(minimum...maximum)
        case .power:
            return isTarget
                ? PowerThresholdAlert.power(minimum, unit: .watts, metric: metric)
                : PowerRangeAlert.power(minimum...maximum, unit: .watts, metric: metric)
        case .powerZone: return PowerZoneAlert(zone: Int(minimum))
        case .speed:
            return isTarget
                ? SpeedThresholdAlert.speed(minimum, unit: .metersPerSecond, metric: metric)
                : SpeedRangeAlert.speed(minimum...maximum, unit: .metersPerSecond, metric: metric)
        }
    }

    init?(_ alert: any WorkoutAlert) {
        let isAverage = alert.metric == .average
        func create<Unit: Dimension>(_ kind: Kind, _ lower: Measurement<Unit>, _ upper: Measurement<Unit>, _ unit: Unit) -> AlertRecord {
            AlertRecord(kind: kind, minimum: lower.converted(to: unit).value, maximum: upper.converted(to: unit).value, isAverage: isAverage)
        }
        switch alert {
        case let alert as HeartRateRangeAlert: self = create(.heartRate, alert.target.lowerBound, alert.target.upperBound, Self.perMinute)
        case let alert as HeartRateZoneAlert: self.init(kind: .heartRateZone, minimum: Double(alert.zone), maximum: Double(alert.zone), isAverage: false)
        case let alert as CadenceThresholdAlert: self = create(.cadence, alert.target, alert.target, Self.perMinute)
        case let alert as CadenceRangeAlert: self = create(.cadence, alert.target.lowerBound, alert.target.upperBound, Self.perMinute)
        case let alert as PowerThresholdAlert: self = create(.power, alert.target, alert.target, .watts)
        case let alert as PowerRangeAlert: self = create(.power, alert.target.lowerBound, alert.target.upperBound, .watts)
        case let alert as PowerZoneAlert: self.init(kind: .powerZone, minimum: Double(alert.zone), maximum: Double(alert.zone), isAverage: false)
        case let alert as SpeedThresholdAlert: self = create(.speed, alert.target, alert.target, .metersPerSecond)
        case let alert as SpeedRangeAlert: self = create(.speed, alert.target.lowerBound, alert.target.upperBound, .metersPerSecond)
        default: return nil
        }
    }
}

extension StepRecord {
    init(_ step: WorkoutStep, isRecovery: Bool = false) {
        self.init(isRecovery: isRecovery, goal: GoalRecord(step.goal), alert: step.alert.flatMap { AlertRecord($0) }, name: step.displayName)
    }
}

extension PlanRecord {
    init(_ plan: WorkoutPlan) {
        switch plan.workout {
        case let .custom(workout):
            self.init(
                id: plan.id,
                kind: .custom,
                sport: SportRecord(workout.activity, workout.location),
                name: workout.displayName,
                warmUp: workout.warmup.map { StepRecord($0) },
                blocks: workout.blocks.map { block in
                    BlockRecord(steps: block.steps.map { StepRecord($0.step, isRecovery: $0.purpose == .recovery) }, repeat: block.iterations)
                },
                coolDown: workout.cooldown.map { StepRecord($0) })
        case let .goal(workout):
            self.init(
                id: plan.id,
                kind: .singleGoal,
                sport: SportRecord(workout.activity, workout.location, workout.swimmingLocation),
                goal: GoalRecord(workout.goal))
        case let .pacer(workout):
            self.init(
                id: plan.id,
                kind: .pacer,
                sport: SportRecord(workout.activity, workout.location),
                distance: workout.distance.converted(to: .meters).value,
                seconds: workout.time.converted(to: .seconds).value)
        case let .swimBikeRun(workout):
            self.init(id: plan.id, kind: .swimBikeRun, name: workout.displayName, sports: workout.activities.map {
                switch $0 {
                case let .swimming(location): SportRecord(.swimming, .unknown, location)
                case let .cycling(location): SportRecord(.cycling, location)
                case let .running(location): SportRecord(.running, location)
                @unknown default: SportRecord(.other, .unknown)
                }
            })
        @unknown default:
            self.init(id: plan.id, kind: .singleGoal, sport: SportRecord(plan.workout.activity, .unknown))
        }
    }
}

private enum WatchiousWorkoutPlans {
    private static var scheduler: WorkoutScheduler { .shared }

    static func open(_ json: String) async throws {
        let plan = try JSONDecoder().decode(PlanRecord.self, from: Data(json.utf8)).createPlan()
        do {
            try await plan.openInWorkoutApp()
        } catch StateError.workoutApplicationNotInstalled {
            throw PlanFailure(errorDescription: "The watch has no Workout app: the user has removed it.")
        }
    }

    static func getScheduled() async -> [ScheduledPlanRecord] {
        await scheduler.scheduledWorkouts.map {
            ScheduledPlanRecord(plan: PlanRecord($0.plan), date: getParts($0.date), isComplete: $0.complete)
        }
    }

    // change is WorkoutKitPlans.PlanChange.
    static func change(_ change: Int32, _ json: String) async throws {
        let record = try JSONDecoder().decode(ScheduledPlanRecord.self, from: Data(json.utf8))
        if change == 0 {
            guard WorkoutScheduler.isSupported else {
                throw WatchiousUnsupportedPlan("This watch can't schedule workouts.")
            }
            let date = DateComponents(
                year: record.date[0], month: record.date[1], day: record.date[2], hour: record.date[3], minute: record.date[4])
            await scheduler.schedule(try record.plan.createPlan(), at: date)
            return
        }
        // The watch compares the whole plan, so it gets its own back.
        for scheduled in await scheduler.scheduledWorkouts where scheduled.plan.id == record.plan.id && getParts(scheduled.date) == record.date {
            if change == 1 {
                await scheduler.remove(scheduled.plan, at: scheduled.date)
            } else {
                await scheduler.markComplete(scheduled.plan, at: scheduled.date)
            }
        }
    }

    static func requestPermission() async -> [Int] {
        [await scheduler.requestAuthorization().rawValue]
    }

    private static func getParts(_ date: DateComponents) -> [Int] {
        [date.year ?? 1, date.month ?? 1, date.day ?? 1, date.hour ?? 0, date.minute ?? 0]
    }
}

@_cdecl("watchious_health_get_maximum_plans")
public func watchiousHealthGetMaximumPlans() -> Int32 {
    Int32(WorkoutScheduler.maxAllowedScheduledWorkoutCount)
}

@_cdecl("watchious_health_open_plan")
public func watchiousHealthOpenPlan(_ plan: UnsafePointer<CChar>, _ token: Int64) {
    let json = String(cString: plan)
    WatchiousHealthAnswers.answer(token) {
        try await WatchiousWorkoutPlans.open(json)
        return [String]()
    }
}

@_cdecl("watchious_health_request_plan_permission")
public func watchiousHealthRequestPlanPermission(_ token: Int64) {
    WatchiousHealthAnswers.answer(token) { await WatchiousWorkoutPlans.requestPermission() }
}

@_cdecl("watchious_health_get_plans")
public func watchiousHealthGetPlans(_ token: Int64) {
    WatchiousHealthAnswers.answer(token) { await WatchiousWorkoutPlans.getScheduled() }
}

@_cdecl("watchious_health_change_plan")
public func watchiousHealthChangePlan(_ change: Int32, _ scheduled: UnsafePointer<CChar>, _ token: Int64) {
    let json = String(cString: scheduled)
    WatchiousHealthAnswers.answer(token) {
        try await WatchiousWorkoutPlans.change(change, json)
        return [String]()
    }
}
