import Foundation
import HealthKit

// Reading, adding up and saving the records of Health for Watchious.Health (watchOS/HealthKitRecords.cs).

// Watchious.Health.HealthRecordType
private enum HealthRecordType: Int32, Codable, CaseIterable {
    case steps = 0
    case activeCaloriesBurned = 1
    case heartRate = 2
    case restingHeartRate = 3
    case heartRateVariabilitySdnn = 4
    case oxygenSaturation = 5
    case vo2Max = 6
    case hydration = 7
    case sleepSession = 8
    case mindfulnessSession = 9
    case stateOfMind = 10
    case activityRings = 11
    case workoutEffort = 12

    struct Quantity {
        let type: HKQuantityType
        let unit: HKUnit
        var isAddedUp = false
        // HealthKit's percentages go from 0 to 1.
        var factor = 1.0
    }

    // Null for what isn't a quantity.
    var quantity: Quantity? {
        let perMinute = HKUnit.count().unitDivided(by: .minute())
        return switch self {
        case .steps: Quantity(type: HKQuantityType(.stepCount), unit: .count(), isAddedUp: true)
        case .activeCaloriesBurned: Quantity(type: HKQuantityType(.activeEnergyBurned), unit: .kilocalorie(), isAddedUp: true)
        case .heartRate: Quantity(type: HKQuantityType(.heartRate), unit: perMinute)
        case .restingHeartRate: Quantity(type: HKQuantityType(.restingHeartRate), unit: perMinute)
        case .heartRateVariabilitySdnn: Quantity(type: HKQuantityType(.heartRateVariabilitySDNN), unit: .secondUnit(with: .milli))
        case .oxygenSaturation: Quantity(type: HKQuantityType(.oxygenSaturation), unit: .percent(), factor: 100)
        case .vo2Max: Quantity(type: HKQuantityType(.vo2Max), unit: HKUnit(from: "ml/kg*min"))
        case .hydration: Quantity(type: HKQuantityType(.dietaryWater), unit: .liter(), isAddedUp: true)
        case .workoutEffort: Quantity(type: HKQuantityType(.workoutEffortScore), unit: .appleEffortScore())
        case .sleepSession, .mindfulnessSession, .stateOfMind, .activityRings: nil
        }
    }

    // Null for the rings, which HealthKit works out and no app can save.
    var sampleType: HKSampleType? {
        switch self {
        case .sleepSession: HKCategoryType(.sleepAnalysis)
        case .mindfulnessSession: HKCategoryType(.mindfulSession)
        case .stateOfMind: HKObjectType.stateOfMindType()
        case .activityRings: nil
        default: quantity?.type
        }
    }

    var objectType: HKObjectType {
        sampleType ?? HKObjectType.activitySummaryType()
    }

    static func from(bits: Int32) -> [HealthRecordType] {
        allCases.filter { bits & (1 << $0.rawValue) != 0 }
    }
}

// Watchious.Health.HealthSample. The times are seconds since 1970.
private struct HealthSample: Codable {
    let type: HealthRecordType
    var id = ""
    let start: Double
    let end: Double
    var value = 0.0
    var kind = 0
    var labels: [Int] = []
    var associations: [Int] = []
    var workoutId: String?
    var sessionId: String?
    var values: [HealthValue]?
    var origin: String?
    var rings: HealthRings?
}

// Watchious.Health.HealthValue
private struct HealthValue: Codable {
    let time: Double
    let value: Double
}

// Watchious.Health.HealthRings
private struct HealthRings: Codable {
    let day: String
    var energy: Double?
    var energyGoal: Double?
    var move: Double?
    var moveGoal: Double?
    let exercise: Double
    let exerciseGoal: Double?
    let stand: Double
    let standGoal: Double?
    let isPaused: Bool
}

// Watchious.Health.HealthSum
private struct HealthSum: Codable {
    let start: Double
    let end: Double
    let value: Double
    let origins: [String]
}

private enum WatchiousHealthRecords {
    private static var store: HKHealthStore { WatchiousWorkout.shared.store }

    static func requestAuthorization(read: [HealthRecordType], share: [HealthRecordType], token: Int64) {
        store.requestAuthorization(toShare: Set(share.compactMap(\.sampleType)), read: Set(read.map(\.objectType))) { _, error in
            WatchiousHealthAnswers.answer(token, [String](), error)
        }
    }

    static func read(_ type: HealthRecordType, _ start: Date, _ end: Date, _ token: Int64) {
        guard let sampleType = type.sampleType else {
            readRings(start, end, token)
            return
        }
        guard type != .heartRate else {
            readHeartRates(start, end, token)
            return
        }
        let query = HKSampleQuery(
            sampleType: sampleType,
            predicate: HKQuery.predicateForSamples(withStart: start, end: end, options: .strictStartDate),
            limit: HKObjectQueryNoLimit,
            sortDescriptors: [NSSortDescriptor(key: HKSampleSortIdentifierStartDate, ascending: true)]
        ) { _, samples, error in
            WatchiousHealthAnswers.answer(token, (samples ?? []).map { toSample(type, $0) }, error)
        }
        store.execute(query)
    }

    private static func readHeartRates(_ start: Date, _ end: Date, _ token: Int64) {
        WatchiousHealthAnswers.answer(token) {
            let inTime = HKQuery.predicateForSamples(withStart: start, end: end, options: .strictStartDate)
            let samples = try await HKSampleQueryDescriptor(
                predicates: [.quantitySample(type: HKQuantityType(.heartRate), predicate: inTime)],
                sortDescriptors: [SortDescriptor(\.startDate)]
            ).result(for: store)
            let values = try await readValues(samples.filter { $0.count > 1 })
            return samples.map { sample in
                var result = toSample(.heartRate, sample)
                result.values = values[sample.uuid]
                return result
            }
        }
    }

    // A workout's heart rates are one sample, whose quantity is only their average.
    private static func readValues(_ samples: [HKQuantitySample]) async throws -> [UUID: [HealthValue]] {
        guard !samples.isEmpty else {
            return [:]
        }
        let query = HKQuantitySeriesSampleQueryDescriptor(
            predicate: .quantitySample(type: HKQuantityType(.heartRate), predicate: HKQuery.predicateForObjects(with: Set(samples.map(\.uuid)))),
            options: [.includeSample, .orderByQuantitySampleStartDate])
        let unit = HKUnit.count().unitDivided(by: .minute())
        var values: [UUID: [HealthValue]] = [:]
        for try await result in query.results(for: store) {
            guard let sample = result.sample else {
                continue
            }
            let value = HealthValue(time: result.dateInterval.start.timeIntervalSince1970, value: result.quantity.doubleValue(for: unit))
            values[sample.uuid, default: []].append(value)
        }
        return values
    }

    private static func toSample(_ type: HealthRecordType, _ sample: HKSample) -> HealthSample {
        var result = HealthSample(
            type: type,
            id: sample.uuid.uuidString,
            start: sample.startDate.timeIntervalSince1970,
            end: sample.endDate.timeIntervalSince1970,
            origin: sample.sourceRevision.source.bundleIdentifier)
        if let quantity = type.quantity, let sample = sample as? HKQuantitySample {
            result.value = sample.quantity.doubleValue(for: quantity.unit) * quantity.factor
        } else if let sample = sample as? HKCategorySample {
            result.kind = sample.value
            // SleepSessions.SessionIdKey of Kebechet.Types.Health
            result.sessionId = sample.metadata?["KebechetHealthSleepSessionId"] as? String
        } else if let sample = sample as? HKStateOfMind {
            result.kind = sample.kind.rawValue
            result.value = sample.valence
            result.labels = sample.labels.map(\.rawValue)
            result.associations = sample.associations.map(\.rawValue)
        }
        return result
    }

    private static func readRings(_ start: Date, _ end: Date, _ token: Int64) {
        let calendar = Calendar(identifier: .gregorian)
        // HealthKit wants the calendar in the components too.
        func components(_ date: Date) -> DateComponents {
            calendar.dateComponents([.calendar, .era, .year, .month, .day], from: date)
        }
        // The last day is included, unless the time ends as it begins.
        let last = max(start, end.addingTimeInterval(-1))
        let predicate = HKQuery.predicate(forActivitySummariesBetweenStart: components(start), end: components(last))
        let query = HKActivitySummaryQuery(predicate: predicate) { _, summaries, error in
            WatchiousHealthAnswers.answer(token, (summaries ?? []).map { toSample($0, calendar) }, error)
        }
        store.execute(query)
    }

    private static func toSample(_ summary: HKActivitySummary, _ calendar: Calendar) -> HealthSample {
        let day = summary.dateComponents(for: calendar)
        let start = (calendar.date(from: day) ?? .distantPast).timeIntervalSince1970
        let isMoveTime = summary.activityMoveMode == .appleMoveTime
        let rings = HealthRings(
            day: String(format: "%04d-%02d-%02d", day.year ?? 1, day.month ?? 1, day.day ?? 1),
            energy: isMoveTime ? nil : summary.activeEnergyBurned.doubleValue(for: .kilocalorie()),
            energyGoal: isMoveTime ? nil : summary.activeEnergyBurnedGoal.doubleValue(for: .kilocalorie()),
            move: isMoveTime ? summary.appleMoveTime.doubleValue(for: .minute()) : nil,
            moveGoal: isMoveTime ? summary.appleMoveTimeGoal.doubleValue(for: .minute()) : nil,
            exercise: summary.appleExerciseTime.doubleValue(for: .minute()),
            exerciseGoal: summary.exerciseTimeGoal?.doubleValue(for: .minute()),
            stand: summary.appleStandHours.doubleValue(for: .count()),
            standGoal: summary.standHoursGoal?.doubleValue(for: .count()),
            isPaused: summary.isPaused)
        return HealthSample(type: .activityRings, start: start, end: start, rings: rings)
    }

    // Without a step it is one sum for the whole time.
    static func sumUp(_ type: HealthRecordType, _ start: Date, _ end: Date, _ step: DateComponents?, _ token: Int64) {
        guard let quantity = type.quantity else {
            WatchiousHealthAnswers.answer(token, [HealthSum](), HKError(.errorInvalidArgument))
            return
        }
        let predicate = HKQuery.predicateForSamples(withStart: start, end: end, options: .strictStartDate)
        let options: HKStatisticsOptions = quantity.isAddedUp ? [.cumulativeSum, .separateBySource] : [.discreteAverage, .separateBySource]
        // Health tells that it has nothing to add up as an error.
        func ignoringNoData(_ error: Error?) -> Error? {
            (error as? HKError)?.code == .errorNoData ? nil : error
        }
        guard let step else {
            store.execute(HKStatisticsQuery(quantityType: quantity.type, quantitySamplePredicate: predicate, options: options) { _, statistics, error in
                let sum = statistics.flatMap { toSum(quantity, $0, start, end) }
                WatchiousHealthAnswers.answer(token, sum.map { [$0] } ?? [], ignoringNoData(error))
            })
            return
        }
        let query = HKStatisticsCollectionQuery(
            quantityType: quantity.type, quantitySamplePredicate: predicate, options: options, anchorDate: start, intervalComponents: step)
        query.initialResultsHandler = { _, collection, error in
            var sums: [HealthSum] = []
            collection?.enumerateStatistics(from: start, to: end) { statistics, _ in
                if let sum = toSum(quantity, statistics, statistics.startDate, statistics.endDate) {
                    sums.append(sum)
                }
            }
            WatchiousHealthAnswers.answer(token, sums, ignoringNoData(error))
        }
        store.execute(query)
    }

    private static func toSum(_ quantity: HealthRecordType.Quantity, _ statistics: HKStatistics, _ start: Date, _ end: Date) -> HealthSum? {
        guard let value = quantity.isAddedUp ? statistics.sumQuantity() : statistics.averageQuantity() else {
            return nil
        }
        return HealthSum(
            start: start.timeIntervalSince1970,
            end: end.timeIntervalSince1970,
            value: value.doubleValue(for: quantity.unit) * quantity.factor,
            origins: (statistics.sources ?? []).map(\.bundleIdentifier))
    }

    static func save(_ json: String, _ token: Int64) {
        do {
            let records = try JSONDecoder().decode([HealthSample].self, from: Data(json.utf8))
            guard records.allSatisfy({ $0.type != .workoutEffort }) else {
                saveEffort(records, token)
                return
            }
            let samples = try records.map(toObject)
            store.save(samples) { _, error in
                WatchiousHealthAnswers.answer(token, samples.map(\.uuid.uuidString), error)
            }
        } catch {
            WatchiousHealthAnswers.answer(token, [String](), error)
        }
    }

    // Health only takes one together with its workout.
    private static func saveEffort(_ records: [HealthSample], _ token: Int64) {
        WatchiousHealthAnswers.answer(token) {
            var ids: [String] = []
            for record in records {
                ids.append(try await WatchiousAppleWorkouts.saveEffort(record.value, record.workoutId ?? ""))
            }
            return ids
        }
    }

    // C# has checked the values: HealthKit ends an app that gives it others.
    private static func toObject(_ sample: HealthSample) throws -> HKSample {
        let start = Date(timeIntervalSince1970: sample.start)
        let end = Date(timeIntervalSince1970: sample.end)
        switch sample.type {
        case .mindfulnessSession:
            return HKCategorySample(
                type: HKCategoryType(.mindfulSession), value: HKCategoryValue.notApplicable.rawValue, start: start, end: end)
        case .stateOfMind:
            return HKStateOfMind(
                date: start,
                kind: HKStateOfMind.Kind(rawValue: sample.kind) ?? .momentaryEmotion,
                valence: sample.value,
                labels: sample.labels.compactMap(HKStateOfMind.Label.init),
                associations: sample.associations.compactMap(HKStateOfMind.Association.init))
        default:
            guard let quantity = sample.type.quantity else {
                throw HKError(.errorInvalidArgument)
            }
            return HKQuantitySample(
                type: quantity.type,
                quantity: HKQuantity(unit: quantity.unit, doubleValue: sample.value / quantity.factor),
                start: start,
                end: end)
        }
    }

    // What the watch still has, and what the user allows, whichever is later.
    static func getEarliestDate(_ type: HealthRecordType, _ token: Int64) {
        let kept = store.earliestPermittedSampleDate()
        store.getEarliestAuthorizedSampleDate(for: [type.objectType]) { dates, error in
            let allowed = dates?[type.objectType] ?? kept
            WatchiousHealthAnswers.answer(token, [max(kept, allowed).timeIntervalSince1970], error)
        }
    }
}

// For one question together with a workout's types. The bits are 1 << a Watchious.Health.HealthRecordType.
func watchiousHealthRecordTypes(toRead bits: Int32) -> Set<HKObjectType> {
    Set(HealthRecordType.from(bits: bits).map(\.objectType))
}

func watchiousHealthRecordTypes(toShare bits: Int32) -> Set<HKSampleType> {
    Set(HealthRecordType.from(bits: bits).compactMap(\.sampleType))
}

// The bits are 1 << a Watchious.Health.HealthRecordType.
@_cdecl("watchious_health_records_request_authorization")
public func watchiousHealthRecordsRequestAuthorization(_ readBits: Int32, _ shareBits: Int32, _ token: Int64) {
    WatchiousHealthRecords.requestAuthorization(
        read: HealthRecordType.from(bits: readBits), share: HealthRecordType.from(bits: shareBits), token: token)
}

// An HKAuthorizationStatus.
@_cdecl("watchious_health_records_sharing_status")
public func watchiousHealthRecordsSharingStatus(_ type: Int32) -> Int32 {
    guard let sampleType = HealthRecordType(rawValue: type)?.sampleType else {
        return Int32(HKAuthorizationStatus.sharingDenied.rawValue)
    }
    return Int32(WatchiousWorkout.shared.store.authorizationStatus(for: sampleType).rawValue)
}

@_cdecl("watchious_health_records_read")
public func watchiousHealthRecordsRead(_ type: Int32, _ start: Double, _ end: Double, _ token: Int64) {
    guard let type = HealthRecordType(rawValue: type) else {
        return
    }
    WatchiousHealthRecords.read(type, Date(timeIntervalSince1970: start), Date(timeIntervalSince1970: end), token)
}

// All of the step is 0 for one sum.
@_cdecl("watchious_health_records_sum_up")
public func watchiousHealthRecordsSumUp(
    _ type: Int32, _ start: Double, _ end: Double, _ months: Int32, _ days: Int32, _ seconds: Double, _ token: Int64
) {
    guard let type = HealthRecordType(rawValue: type) else {
        return
    }
    let isWhole = months == 0 && days == 0 && seconds == 0
    let step = isWhole ? nil : DateComponents(month: Int(months), day: Int(days), second: Int(seconds))
    WatchiousHealthRecords.sumUp(type, Date(timeIntervalSince1970: start), Date(timeIntervalSince1970: end), step, token)
}

@_cdecl("watchious_health_records_save")
public func watchiousHealthRecordsSave(_ json: UnsafePointer<CChar>, _ token: Int64) {
    WatchiousHealthRecords.save(String(cString: json), token)
}

@_cdecl("watchious_health_records_earliest_date")
public func watchiousHealthRecordsEarliestDate(_ type: Int32, _ token: Int64) {
    guard let type = HealthRecordType(rawValue: type) else {
        return
    }
    WatchiousHealthRecords.getEarliestDate(type, token)
}
