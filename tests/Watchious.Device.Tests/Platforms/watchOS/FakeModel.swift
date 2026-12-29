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
            if case .toolOutput? = request.transcript.last {
                await channel.send(.response(action: .appendText(description(of: request), tokenCount: 1)))
                return
            }
            if let schema = request.schema {
                await answer(prompt(of: request), schema: schema, streamingInto: channel)
                return
            }
            switch prompt(of: request) {
            case "count":
                for word in ["one", " two", " three"] {
                    await channel.send(.response(action: .appendText(word, tokenCount: 1)))
                    try await Task.sleep(for: .milliseconds(300))
                }
                await channel.send(.response(action: .updateUsage(
                    input: .init(totalTokenCount: 12, cachedTokenCount: 4), output: .init(totalTokenCount: 5, reasoningTokenCount: 2))))
            case let question where question.hasPrefix("describe"):
                await channel.send(.response(action: .appendText(description(of: request), tokenCount: 1)))
            case "call":
                await channel.send(.reasoning(entryID: "thought", action: .appendText("Hm.", tokenCount: 1)))
                await channel.send(.reasoning(entryID: "thought", action: .updateSignature(Data("sig".utf8), tokenCount: 1)))
                await channel.send(.response(action: .appendText("Let me see.", tokenCount: 1)))
                await channel.send(.toolCalls(entryID: "calls", action: .toolCall(
                    id: "a1", name: "get_weather", action: .appendArguments(#"{"city": "Žilina", "days": 2}"#, tokenCount: 1))))
                // Still in the same answer.
                try await Task.sleep(for: .milliseconds(500))
                await channel.send(.toolCalls(entryID: "calls", action: .toolCall(
                    id: "a2", name: "get_battery", action: .appendArguments("{}", tokenCount: 1))))
                await channel.send(.toolCalls(entryID: "calls", action: .updateUsage(
                    input: .init(totalTokenCount: 20, cachedTokenCount: 6), output: .init(totalTokenCount: 7, reasoningTokenCount: 3))))
            case "call and talk":
                await channel.send(.toolCalls(entryID: "calls", action: .toolCall(
                    id: "a1", name: "get_battery", action: .appendArguments("{}", tokenCount: 1))))
                await channel.send(.response(action: .appendText("One moment.", tokenCount: 1)))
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

        // The framework makes the object from the parts of the text.
        private func answer(
            _ prompt: String, schema: GenerationSchema, streamingInto channel: LanguageModelExecutorGenerationChannel) async {
            let answer = prompt == "sorry" ? "I don't know." : #"{"$type": "run", "name": "Žilina", "minutes": 30, "schema": \#(quoted(json(of: schema)))}"#
            for part in stride(from: 0, to: answer.count, by: 7) {
                await channel.send(.response(action: .appendText(String(answer.dropFirst(part).prefix(7)), tokenCount: 1)))
            }
        }

        private func quoted(_ text: String) -> String {
            (try? JSONEncoder().encode(text)).map { String(decoding: $0, as: UTF8.self) } ?? ""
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
                case .reasoning(let reasoning):
                    let signature = String(decoding: reasoning.signature ?? Data(), as: UTF8.self)
                    return "reasoning: \(text(of: reasoning.segments)) signature \(signature)"
                case .toolCalls(let calls):
                    return "calls: " + calls.map { "\($0.id) \($0.toolName) \($0.arguments.jsonString)" }.joined(separator: ", ")
                case .toolOutput(let output):
                    return "result: \(output.id) \(output.toolName) \(text(of: output.segments))"
                default:
                    return "another entry"
                }
            }
            let tools = request.enabledToolDefinitions.map { tool in
                "tool: \(tool.name), \(tool.description) \(json(of: tool.parameters))"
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
            let mustCall = options.toolCallingMode?.kind == .required
            return (entries + tools + [numbers, isDeep ? "deep" : "not deep", mustCall ? "must call" : "may call"]).joined(separator: "\n")
        }

        private func json(of schema: GenerationSchema) -> String {
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
            return (try? encoder.encode(schema)).map { String(decoding: $0, as: UTF8.self) } ?? ""
        }

        private func text(of segments: [Transcript.Segment]) -> String {
            segments.map { segment in
                switch segment {
                case .text(let text):
                    return text.content
                case .attachment(let attachment):
                    guard case .image(let image) = attachment.content else {
                        return "another attachment"
                    }
                    let size = "\(image.cgImage.width)x\(image.cgImage.height)"
                    return "[\(size), orientation \(image.orientation.rawValue), \(attachment.label ?? "no name")]"
                default:
                    return "another segment"
                }
            }.joined()
        }
    }

    // The framework refuses a question with a reasoning level, tools, a schema or a picture for a model without them.
    let capabilities = LanguageModelCapabilities([.reasoning, .toolCalling, .guidedGeneration, .vision])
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
