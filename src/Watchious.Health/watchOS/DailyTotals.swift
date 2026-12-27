import Foundation
import HealthKit
import os

// What the user did today for Watchious.Health (watchOS/HealthKitDailyTotals.cs): the sums of what the watch and the iPhone have saved in
// Health since midnight, without counting twice what both did.

// The day as the number yyyymmdd, the number of a Watchious.Health.DailyTotal, and its value: NaN when Health has none, or the user
// refused it.
public typealias WatchiousDailyTotalCallback = @convention(c) (Int32, Int32, Double) -> Void

// Watchious.Health.DailyTotal
private enum DailyTotal: Int32, CaseIterable {
    case steps = 0
    case distance = 1
    case floorsClimbed = 2
    case energyBurned = 3

    var type: HKQuantityType {
        switch self {
        case .steps: HKQuantityType(.stepCount)
        case .distance: HKQuantityType(.distanceWalkingRunning)
        case .floorsClimbed: HKQuantityType(.flightsClimbed)
        case .energyBurned: HKQuantityType(.activeEnergyBurned)
        }
    }

    var unit: HKUnit {
        switch self {
        case .steps, .floorsClimbed: .count()
        case .distance: .meter()
        case .energyBurned: .kilocalorie()
        }
    }
}

@MainActor
private final class WatchiousDailyTotals {
    static let shared = WatchiousDailyTotals()

    // C# sets it as the app starts, before anything can come.
    nonisolated(unsafe) static var onTotal: WatchiousDailyTotalCallback?

    private var queries: [HKStatisticsCollectionQuery] = []
    // While C# waits for the first value of each query.
    private var pendingStart: (token: Int64, count: Int, error: Error?)?

    func start(_ bits: Int32, _ token: Int64) {
        stop()
        queries = DailyTotal.allCases.filter { bits & (1 << $0.rawValue) != 0 }.map(query)
        pendingStart = (token, queries.count, nil)
        queries.forEach(WatchiousWorkout.shared.store.execute)
    }

    func stop() {
        queries.forEach(WatchiousWorkout.shared.store.stop)
        queries = []
        if let start = pendingStart {
            pendingStart = nil
            WatchiousWorkout.shared.complete(start.token, start.error)
        }
    }

    // It goes on over midnight, with a sum for each day.
    private func query(_ total: DailyTotal) -> HKStatisticsCollectionQuery {
        let today = Calendar.current.startOfDay(for: Date())
        let query = HKStatisticsCollectionQuery(
            quantityType: total.type,
            quantitySamplePredicate: HKQuery.predicateForSamples(withStart: today, end: nil),
            options: .cumulativeSum,
            anchorDate: today,
            intervalComponents: DateComponents(day: 1))
        query.initialResultsHandler = { query, collection, error in
            let reading = Self.read(total, collection)
            // Before the first steps of the day there is nothing to add up, which is no failure.
            let error = (error as? HKError)?.code == .errorNoData ? nil : error
            Task { @MainActor in
                self.report(query, total, reading, error)
                self.completeStart(query, error)
            }
        }
        query.statisticsUpdateHandler = { query, _, collection, error in
            let reading = Self.read(total, collection)
            Task { @MainActor in
                self.report(query, total, reading, error)
            }
        }
        return query
    }

    private struct Reading: Sendable {
        let day: Int32
        let value: Double
    }

    nonisolated private static func read(_ total: DailyTotal, _ collection: HKStatisticsCollection?) -> Reading {
        let now = Date()
        let parts = Calendar(identifier: .gregorian).dateComponents([.year, .month, .day], from: now)
        let day = (parts.year ?? 0) * 10_000 + (parts.month ?? 0) * 100 + (parts.day ?? 0)
        let sum = collection?.statistics(for: now)?.sumQuantity()?.doubleValue(for: total.unit)
        return Reading(day: Int32(day), value: sum ?? .nan)
    }

    // An older query can still answer after the next start.
    private func report(_ query: HKStatisticsCollectionQuery, _ total: DailyTotal, _ reading: Reading, _ error: Error?) {
        guard queries.contains(where: { $0 === query }) else {
            return
        }
        if let error {
            hostLog.error("The daily totals: \(error.localizedDescription, privacy: .public)")
        } else {
            Self.onTotal?(reading.day, total.rawValue, reading.value)
        }
    }

    private func completeStart(_ query: HKStatisticsCollectionQuery, _ error: Error?) {
        guard var start = pendingStart, queries.contains(where: { $0 === query }) else {
            return
        }
        start.count -= 1
        start.error = start.error ?? error
        pendingStart = start.count > 0 ? start : nil
        if start.count == 0 {
            WatchiousWorkout.shared.complete(start.token, start.error)
        }
    }
}

@_cdecl("watchious_daily_totals_set_callback")
public func watchiousDailyTotalsSetCallback(_ onTotal: WatchiousDailyTotalCallback) {
    WatchiousDailyTotals.onTotal = onTotal
}

// The bits are 1 << the number of a Watchious.Health.DailyTotal.
@_cdecl("watchious_daily_totals_start")
public func watchiousDailyTotalsStart(_ bits: Int32, _ token: Int64) {
    Task { @MainActor in
        WatchiousDailyTotals.shared.start(bits, token)
    }
}

@_cdecl("watchious_daily_totals_stop")
public func watchiousDailyTotalsStop(_ token: Int64) {
    Task { @MainActor in
        WatchiousDailyTotals.shared.stop()
        WatchiousWorkout.shared.complete(token, nil)
    }
}
