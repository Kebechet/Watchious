import Foundation
import FoundationModels

// A model of the tests' own (PrivateCloudComputeTests.cs), as Apple's needs Apple Intelligence and an entitlement. The framework's session,
// its transcript and its errors are the real ones. The prompt says what the model does.
private struct FakeModel: LanguageModel {
    struct Executor: LanguageModelExecutor {
        typealias Model = FakeModel

        struct Configuration: Hashable, Sendable {
        }

        init(configuration: Configuration) {
        }

        func respond(
            to request: LanguageModelExecutorGenerationRequest,
            model: FakeModel,
            streamingInto channel: LanguageModelExecutorGenerationChannel) async throws {
            switch prompt(of: request) {
            case "count":
                for word in ["one", " two", " three"] {
                    await channel.send(.response(action: .appendText(word, tokenCount: 1)))
                    try await Task.sleep(for: .milliseconds(300))
                }
                await channel.send(.response(action: .updateUsage(
                    input: .init(totalTokenCount: 12, cachedTokenCount: 4), output: .init(totalTokenCount: 5, reasoningTokenCount: 2))))
            case "describe":
                await channel.send(.response(action: .appendText(description(of: request), tokenCount: 1)))
            case "wait":
                FakeModelState.shared.isWaiting = true
                do {
                    try await Task.sleep(for: .seconds(60))
                } catch {
                    FakeModelState.shared.wasCancelled = true
                    throw error
                }
            case "no network":
                throw PrivateCloudComputeLanguageModel.Error.networkFailure(.init(debugDescription: "The tests have none."))
            case "limit":
                throw PrivateCloudComputeLanguageModel.Error.quotaLimitReached(
                    .init(resetDate: Date(timeIntervalSince1970: 1_800_000_000), debugDescription: "The tests have none left."))
            case "too long":
                throw LanguageModelError.contextSizeExceeded(.init(contextSize: 1, tokenCount: 2, debugDescription: "The tests ask too much."))
            case "refuse":
                throw LanguageModelError.guardrailViolation(.init(debugDescription: "The tests mustn't."))
            default:
                throw CocoaError(.featureUnsupported)
            }
        }

        private func prompt(of request: LanguageModelExecutorGenerationRequest) -> String {
            guard case .prompt(let prompt)? = request.transcript.last else {
                return ""
            }
            return text(of: prompt.segments)
        }

        private func description(of request: LanguageModelExecutorGenerationRequest) -> String {
            let entries = request.transcript.map { entry in
                switch entry {
                case .instructions(let instructions):
                    return "instructions: \(text(of: instructions.segments))"
                case .prompt(let prompt):
                    return "prompt: \(text(of: prompt.segments))"
                case .response(let response):
                    return "response: \(text(of: response.segments))"
                default:
                    return "another entry"
                }
            }
            let options = request.generationOptions
            let mode = switch options.samplingMode?.kind {
            case .randomTopK(let top, let seed)?:
                "top \(top) seed \(seed ?? 0)"
            case .randomProbabilityThreshold(let threshold, let seed)?:
                "threshold \(threshold) seed \(seed ?? 0)"
            default:
                "no mode"
            }
            let numbers = "temperature \(options.temperature ?? -1), \(options.maximumResponseTokens ?? -1) tokens, \(mode)"
            let isDeep = request.contextOptions.reasoningLevel == .deep
            return (entries + [numbers, isDeep ? "deep" : "not deep"]).joined(separator: "\n")
        }

        private func text(of segments: [Transcript.Segment]) -> String {
            segments.map { segment in
                if case .text(let text) = segment {
                    return text.content
                }
                return "another segment"
            }.joined()
        }
    }

    // The framework refuses a question with a reasoning level for a model without it.
    let capabilities = LanguageModelCapabilities([.reasoning])
    let executorConfiguration = Executor.Configuration()
}

private final class FakeModelState: @unchecked Sendable {
    static let shared = FakeModelState()

    private let lock = NSLock()
    private var waiting = false
    private var cancelled = false

    var isWaiting: Bool {
        get { lock.withLock { waiting } }
        set { lock.withLock { waiting = newValue } }
    }

    var wasCancelled: Bool {
        get { lock.withLock { cancelled } }
        set { lock.withLock { cancelled = newValue } }
    }
}

@_cdecl("watchious_tests_ask_model")
public func watchiousTestsAskModel(_ request: UnsafePointer<CChar>, _ question: Int64) {
    WatchiousModel.shared.ask(String(cString: request), question: question, model: FakeModel())
}

@_cdecl("watchious_tests_is_model_waiting")
public func watchiousTestsIsModelWaiting() -> Int32 {
    FakeModelState.shared.isWaiting ? 1 : 0
}

@_cdecl("watchious_tests_was_model_cancelled")
public func watchiousTestsWasModelCancelled() -> Int32 {
    FakeModelState.shared.wasCancelled ? 1 : 0
}
