import Foundation
import HealthKit

// The answers of Watchious.Health's calls that are more than a number (watchOS/HealthKitAnswers.cs).

// The call's token, an HKError's code (0 without an error, -1 for one that isn't HealthKit's, -2 for WatchiousUnsupportedPlan), and the answer as JSON or the error's text.
public typealias WatchiousHealthAnswerCallback = @convention(c) (Int64, Int32, UnsafePointer<CChar>) -> Void

enum WatchiousHealthAnswers {
    // C# sets it before its first call.
    nonisolated(unsafe) static var onAnswer: WatchiousHealthAnswerCallback?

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
            let code = (error as? HKError).map { Int32($0.code.rawValue) } ?? (error is WatchiousUnsupportedPlan ? -2 : -1)
            error.localizedDescription.withCString { onAnswer(token, code, $0) }
        }
    }

    static func answer<Value: Encodable>(_ token: Int64, _ ask: @escaping @Sendable () async throws -> Value) {
        Task {
            do {
                answer(token, try await ask(), nil)
            } catch {
                answer(token, [String](), error)
            }
        }
    }
}

@_cdecl("watchious_health_set_answer_callback")
public func watchiousHealthSetAnswerCallback(_ onAnswer: WatchiousHealthAnswerCallback) {
    WatchiousHealthAnswers.onAnswer = onAnswer
}
