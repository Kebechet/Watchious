import Foundation
import HealthKit
import os

// The heart rate without a workout for Watchious.Health (watchOS/HealthKitHeartRate.cs). watchOS has no sensor for it that an app
// can read, only what the watch saves in Health: every few minutes, and every few seconds while a workout session runs.

// Numbers in pairs, the beats per minute and when in seconds since 1970, and how many numbers there are. Then whether they are
// live.
public typealias WatchiousHeartRatesCallback = @convention(c) (UnsafePointer<Double>, Int32, Int32) -> Void
// A token for watchious_work_done, and the numbers as above.
public typealias WatchiousBackgroundHeartRatesCallback = @convention(c) (Int64, UnsafePointer<Double>, Int32) -> Void

@MainActor
private final class WatchiousHeartRate {
    static let shared = WatchiousHeartRate()

    // C# sets them as the app starts, before anything can come.
    nonisolated(unsafe) static var onHeartRates: WatchiousHeartRatesCallback?
    nonisolated(unsafe) static var onBackgroundHeartRates: WatchiousBackgroundHeartRatesCallback?

    // An older one says nothing about the user's heart now.
    private static let maxAge: TimeInterval = 24 * 60 * 60
    private static let sinceKey = "watchious.heartRate.since"
    private static let anchorKey = "watchious.heartRate.anchor"

    private let type = HKQuantityType(.heartRate)
    private var store: HKHealthStore { WatchiousWorkout.shared.store }
    private var query: HKAnchoredObjectQuery?
    private var observer: HKObserverQuery?
    private var lastDelivery: Task<Void, Never>?

    func start(_ token: Int64) {
        stop()
        let predicate = HKQuery.predicateForSamples(withStart: Date(timeIntervalSinceNow: -Self.maxAge), end: nil)
        let query = HKAnchoredObjectQuery(type: type, predicate: predicate, anchor: nil, limit: HKObjectQueryNoLimit) { query, samples, _, _, error in
            let readings = self.readings(samples)
            Task { @MainActor in
                WatchiousWorkout.shared.complete(token, error)
                if self.query === query {
                    // Of what the watch recorded before, only the last one.
                    self.report(readings.suffix(1))
                }
            }
        }
        query.updateHandler = { query, samples, _, _, error in
            let readings = self.readings(samples)
            Task { @MainActor in
                if let error {
                    hostLog.error("The heart rate stopped: \(error.localizedDescription, privacy: .public)")
                } else if self.query === query {
                    self.report(readings[...])
                }
            }
        }
        self.query = query
        store.execute(query)
    }

    func stop() {
        if let query {
            store.stop(query)
        }
        query = nil
    }

    private func report(_ readings: ArraySlice<Reading>) {
        for reading in readings {
            let isLive = WatchiousWorkout.shared.isRunning(at: reading.date)
            Self.onHeartRates?([reading.beatsPerMinute, reading.date.timeIntervalSince1970], 2, isLive ? 1 : 0)
        }
    }

    private struct Reading: Sendable {
        let beatsPerMinute: Double
        let date: Date
    }

    // The oldest first. During a workout one sample can have several heart rates, of which this takes the last.
    nonisolated private func readings(_ samples: [HKSample]?) -> [Reading] {
        let unit = HKUnit.count().unitDivided(by: .minute())
        return (samples ?? [])
            .compactMap { $0 as? HKDiscreteQuantitySample }
            .map { Reading(beatsPerMinute: $0.mostRecentQuantity.doubleValue(for: unit), date: $0.mostRecentQuantityDateInterval.end) }
            .sorted { $0.date < $1.date }
    }

    // HealthKit starts the app for the new samples, and this has to run at each of its starts.
    func startInBackground(_ token: Int64) {
        guard observer == nil else {
            WatchiousWorkout.shared.complete(token, nil)
            return
        }
        store.getRequestStatusForAuthorization(toShare: [], read: [type]) { status, error in
            Task { @MainActor in
                // The user wasn't asked yet, or HealthKit doesn't tell.
                guard status == .unnecessary, self.observer == nil else {
                    WatchiousWorkout.shared.complete(token, error)
                    return
                }
                self.observe()
                self.store.enableBackgroundDelivery(for: self.type, frequency: .hourly) { _, error in
                    WatchiousWorkout.shared.complete(token, error)
                }
            }
        }
    }

    private func observe() {
        if UserDefaults.standard.object(forKey: Self.sinceKey) == nil {
            UserDefaults.standard.set(Date(), forKey: Self.sinceKey)
        }
        let observer = HKObserverQuery(sampleType: type, predicate: nil) { _, completion, error in
            // HealthKit waits for it before it suspends the app, and gives up on an app that doesn't call it.
            nonisolated(unsafe) let completion = completion
            Task { @MainActor in
                if let error {
                    hostLog.error("The heart rate in the background: \(error.localizedDescription, privacy: .public)")
                } else {
                    await self.deliverNew()
                }
                completion()
            }
        }
        self.observer = observer
        store.execute(observer)
    }

    // One after the other, since each goes on where the last one ended.
    private func deliverNew() async {
        let previous = lastDelivery
        let delivery = Task {
            await previous?.value
            await self.deliver()
        }
        lastDelivery = delivery
        await delivery.value
    }

    private func deliver() async {
        let defaults = UserDefaults.standard
        let since = defaults.object(forKey: Self.sinceKey) as? Date
        let anchor = defaults.data(forKey: Self.anchorKey).flatMap {
            try? NSKeyedUnarchiver.unarchivedObject(ofClass: HKQueryAnchor.self, from: $0)
        }
        let predicate = HKQuery.predicateForSamples(withStart: since, end: nil)
        let descriptor = HKAnchoredObjectQueryDescriptor(predicates: [.quantitySample(type: type, predicate: predicate)], anchor: anchor)
        do {
            let result = try await descriptor.result(for: store)
            let readings = readings(result.addedSamples)
            if let onReceived = Self.onBackgroundHeartRates, !readings.isEmpty {
                let numbers = readings.flatMap { [$0.beatsPerMinute, $0.date.timeIntervalSince1970] }
                await WatchiousPendingWork.shared.run { onReceived($0, numbers, Int32(numbers.count)) }
            }
            defaults.set(try NSKeyedArchiver.archivedData(withRootObject: result.newAnchor, requiringSecureCoding: true), forKey: Self.anchorKey)
        } catch {
            hostLog.error("The heart rate in the background: \(error.localizedDescription, privacy: .public)")
        }
    }
}

@_cdecl("watchious_heart_rate_set_callbacks")
public func watchiousHeartRateSetCallbacks(
    _ onHeartRates: WatchiousHeartRatesCallback,
    _ onBackgroundHeartRates: WatchiousBackgroundHeartRatesCallback
) {
    WatchiousHeartRate.onHeartRates = onHeartRates
    WatchiousHeartRate.onBackgroundHeartRates = onBackgroundHeartRates
}

@_cdecl("watchious_heart_rate_start")
public func watchiousHeartRateStart(_ token: Int64) {
    Task { @MainActor in
        WatchiousHeartRate.shared.start(token)
    }
}

@_cdecl("watchious_heart_rate_stop")
public func watchiousHeartRateStop(_ token: Int64) {
    Task { @MainActor in
        WatchiousHeartRate.shared.stop()
        WatchiousWorkout.shared.complete(token, nil)
    }
}

@_cdecl("watchious_heart_rate_start_in_background")
public func watchiousHeartRateStartInBackground(_ token: Int64) {
    Task { @MainActor in
        WatchiousHeartRate.shared.startInBackground(token)
    }
}
