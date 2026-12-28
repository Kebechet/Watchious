import Foundation
import HealthKit

// Reading, adding up and saving the records of Health for Watchious.Health (watchOS/HealthKitRecords.cs).

// The call's token, an HKError's code (0 without an error, -1 for one that isn't HealthKit's), and the answer as JSON or the error's text.
public typealias WatchiousHealthRecordsCallback = @convention(c) (Int64, Int32, UnsafePointer<CChar>) -> Void

// Watchious.Health.HealthRecordType
private enum HealthRecordType: Int32, Codable, CaseIterable {
    case steps = 0
    case activeEnergy = 1
    case heartRate = 2
    case restingHeartRate = 3
    case heartRateVariability = 4
    case oxygenSaturation = 5
    case vo2Max = 6
    case hydration = 7
    case sleep = 8
    case mindfulSession = 9
    case stateOfMind = 10
    case activityRings = 11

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
        case .activeEnergy: Quantity(type: HKQuantityType(.activeEnergyBurned), unit: .kilocalorie(), isAddedUp: true)
        case .heartRate: Quantity(type: HKQuantityType(.heartRate), unit: perMinute)
        case .restingHeartRate: Quantity(type: HKQuantityType(.restingHeartRate), unit: perMinute)
        case .heartRateVariability: Quantity(type: HKQuantityType(.heartRateVariabilitySDNN), unit: .secondUnit(with: .milli))
        case .oxygenSaturation: Quantity(type: HKQuantityType(.oxygenSaturation), unit: .percent(), factor: 100)
        case .vo2Max: Quantity(type: HKQuantityType(.vo2Max), unit: HKUnit(from: "ml/kg*min"))
        case .hydration: Quantity(type: HKQuantityType(.dietaryWater), unit: .liter(), isAddedUp: true)
        case .sleep, .mindfulSession, .stateOfMind, .activityRings: nil
        }
    }

    // Null for the rings, which HealthKit works out and no app can save.
    var sampleType: HKSampleType? {
        switch self {
        case .sleep: HKCategoryType(.sleepAnalysis)
        case .mindfulSession: HKCategoryType(.mindfulSession)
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
    var origin: String?
    var rings: HealthRings?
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
    // C# sets it before its first call.
    nonisolated(unsafe) static var onAnswer: WatchiousHealthRecordsCallback?

    private static var store: HKHealthStore { WatchiousWorkout.shared.store }

    static func answer(_ token: Int64, _ value: some Encodable, _ error: Error?) {
        guard let onAnswer else {
            return
        }
        do {
            if let error {
                throw error
            }
            let json = String(decoding: try JSONEncoder().encode(value), as: UTF8.self)
            json.withCString { onAnswer(token, 0, $0) }
        } catch {
            let code = (error as? HKError).map { Int32($0.code.rawValue) } ?? -1
            error.localizedDescription.withCString { onAnswer(token, code, $0) }
        }
    }

    static func requestAuthorization(read: [HealthRecordType], share: [HealthRecordType], token: Int64) {
        store.requestAuthorization(toShare: Set(share.compactMap(\.sampleType)), read: Set(read.map(\.objectType))) { _, error in
            answer(token, [String](), error)
        }
    }

    static func read(_ type: HealthRecordType, _ start: Date, _ end: Date, _ token: Int64) {
        guard let sampleType = type.sampleType else {
            readRings(start, end, token)
            return
        }
        let query = HKSampleQuery(
            sampleType: sampleType,
            predicate: HKQuery.predicateForSamples(withStart: start, end: end, options: .strictStartDate),
            limit: HKObjectQueryNoLimit,
            sortDescriptors: [NSSortDescriptor(key: HKSampleSortIdentifierStartDate, ascending: true)]
        ) { _, samples, error in
            answer(token, (samples ?? []).map { toSample(type, $0) }, error)
        }
        store.execute(query)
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
            answer(token, (summaries ?? []).map { toSample($0, calendar) }, error)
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
            answer(token, [HealthSum](), HKError(.errorInvalidArgument))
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
                answer(token, sum.map { [$0] } ?? [], ignoringNoData(error))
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
            answer(token, sums, ignoringNoData(error))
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
            let samples = try JSONDecoder().decode([HealthSample].self, from: Data(json.utf8)).map(toObject)
            store.save(samples) { _, error in
                answer(token, samples.map(\.uuid.uuidString), error)
            }
        } catch {
            answer(token, [String](), error)
        }
    }

    // C# has checked the values: HealthKit ends an app that gives it others.
    private static func toObject(_ sample: HealthSample) throws -> HKSample {
        let start = Date(timeIntervalSince1970: sample.start)
        let end = Date(timeIntervalSince1970: sample.end)
        switch sample.type {
        case .mindfulSession:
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
            answer(token, [max(kept, allowed).timeIntervalSince1970], error)
        }
    }
}

@_cdecl("watchious_health_records_set_callback")
public func watchiousHealthRecordsSetCallback(_ onAnswer: WatchiousHealthRecordsCallback) {
    WatchiousHealthRecords.onAnswer = onAnswer
}

// The bits are 1 << a Watchious.Health.HealthRecordType.
@_cdecl("watchious_health_records_request_authorization")
public func watchiousHealthRecordsRequestAuthorization(_ readBits: Int32, _ shareBits: Int32, _ token: Int64) {
    WatchiousHealthRecords.requestAuthorization(
        read: HealthRecordType.from(bits: readBits), share: HealthRecordType.from(bits: shareBits), token: token)
}

@_cdecl("watchious_health_records_may_save")
public func watchiousHealthRecordsMaySave(_ type: Int32) -> Int32 {
    guard let sampleType = HealthRecordType(rawValue: type)?.sampleType else {
        return 0
    }
    return WatchiousWorkout.shared.store.authorizationStatus(for: sampleType) == .sharingAuthorized ? 1 : 0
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
