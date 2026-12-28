import Foundation
import FoundationModels

// Apple's Foundation Models framework for Watchious.FoundationModels (watchOS/AppleModel.cs).

// The number of the question, and a WatchiousModelMessage as JSON.
public typealias WatchiousModelCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void

// ModelRequest in C#.
struct WatchiousModelRequest: Decodable {
    struct Turn: Decodable {
        let isUser: Bool
        let text: String
    }

    let instructions: String
    let history: [Turn]
    let prompt: String
    let temperature: Double?
    let maximumTokens: Int?
    let topK: Int?
    let topP: Double?
    let seed: Int64?
    let reasoning: String?

    var transcript: Transcript {
        var entries: [Transcript.Entry] = []
        if !instructions.isEmpty {
            entries.append(.instructions(Transcript.Instructions(segments: [Self.segment(instructions)], toolDefinitions: [])))
        }
        for turn in history {
            let segments = [Self.segment(turn.text)]
            entries.append(turn.isUser ? .prompt(Transcript.Prompt(segments: segments)) : .response(Transcript.Response(segments: segments)))
        }
        return Transcript(entries: entries)
    }

    var generationOptions: GenerationOptions {
        GenerationOptions(samplingMode: samplingMode, temperature: temperature, maximumResponseTokens: maximumTokens)
    }

    var contextOptions: ContextOptions {
        switch reasoning {
        case "light":
            return ContextOptions(reasoningLevel: .light)
        case "moderate":
            return ContextOptions(reasoningLevel: .moderate)
        case "deep":
            return ContextOptions(reasoningLevel: .deep)
        default:
            return ContextOptions()
        }
    }

    private var samplingMode: GenerationOptions.SamplingMode? {
        let seed = seed.map { UInt64(bitPattern: $0) }
        if let topK {
            return .random(top: topK, seed: seed)
        }
        if topP == nil && seed == nil {
            return nil
        }
        return .random(probabilityThreshold: topP ?? 1, seed: seed)
    }

    private static func segment(_ text: String) -> Transcript.Segment {
        .text(Transcript.TextSegment(content: text))
    }
}

// AppleModelMessage in C#.
struct WatchiousModelMessage: Encodable {
    struct Usage: Encodable {
        let input: Int
        let cachedInput: Int
        let output: Int
        let reasoning: Int
    }

    var text: String?
    var usage: Usage?
    var isRefused = false
    // The name of a PrivateCloudComputeError.
    var error: String?
    var reason: String?
    var resetsAt: Double?

    init(text: String) {
        self.text = text
    }

    init(usage: LanguageModelSession.Usage) {
        self.usage = Usage(
            input: usage.input.totalTokenCount,
            cachedInput: usage.input.cachedTokenCount,
            output: usage.output.totalTokenCount,
            reasoning: usage.output.reasoningTokenCount)
    }

    init(isRefused: Bool) {
        self.isRefused = isRefused
    }

    init(error: String, reason: String, resetsAt: Date? = nil) {
        self.error = error
        self.reason = reason
        self.resetsAt = resetsAt?.timeIntervalSince1970
    }

    init(_ error: any Error) {
        switch error {
        case PrivateCloudComputeLanguageModel.Error.networkFailure(let failure):
            self.init(error: "NoNetwork", reason: failure.debugDescription)
        case PrivateCloudComputeLanguageModel.Error.quotaLimitReached(let limit):
            self.init(error: "LimitReached", reason: limit.debugDescription, resetsAt: limit.resetDate)
        case PrivateCloudComputeLanguageModel.Error.serviceUnavailable(let failure):
            self.init(error: "ServiceUnavailable", reason: failure.debugDescription)
        case LanguageModelError.rateLimited(let limit):
            self.init(error: "TooManyRequests", reason: limit.debugDescription, resetsAt: limit.resetDate)
        case LanguageModelError.timeout(let failure):
            self.init(error: "Timeout", reason: failure.debugDescription)
        case LanguageModelError.contextSizeExceeded(let failure):
            self.init(error: "ConversationTooLong", reason: failure.debugDescription)
        case LanguageModelError.unsupportedLanguageOrLocale(let failure):
            self.init(error: "LanguageNotSupported", reason: failure.debugDescription)
        case LanguageModelError.guardrailViolation, LanguageModelError.refusal:
            self.init(isRefused: true)
        default:
            self.init(error: "Unknown", reason: String(reflecting: error))
        }
    }
}

final class WatchiousModel: @unchecked Sendable {
    static let shared = WatchiousModel()

    private let lock = NSLock()
    private var callback: WatchiousModelCallback?
    private var questions: [Int64: Task<Void, Never>] = [:]

    func setCallback(_ callback: @escaping WatchiousModelCallback) {
        lock.lock()
        self.callback = callback
        lock.unlock()
    }

    func ask(_ json: String, question: Int64, model: some LanguageModel) {
        // Under the lock, as an answer that fails at once ends before the task is in the list.
        lock.lock()
        questions[question] = Task.detached {
            await self.answer(json, question: question, model: model)
            self.end(question)
        }
        lock.unlock()
    }

    func cancel(_ question: Int64) {
        end(question)?.cancel()
    }

    private func answer(_ json: String, question: Int64, model: some LanguageModel) async {
        do {
            let request = try JSONDecoder().decode(WatchiousModelRequest.self, from: Data(json.utf8))
            let session = LanguageModelSession(model: model, transcript: request.transcript)
            let answers = session.streamResponse(to: request.prompt, options: request.generationOptions, contextOptions: request.contextOptions)
            for try await answer in answers {
                send(WatchiousModelMessage(text: answer.content), question)
            }
            // The session is new for each question, so it is the usage of this one.
            send(WatchiousModelMessage(usage: session.usage), question)
        } catch {
            send(WatchiousModelMessage(error), question)
        }
    }

    private func send(_ message: WatchiousModelMessage, _ question: Int64) {
        lock.lock()
        let callback = callback
        lock.unlock()
        guard let json = try? JSONEncoder().encode(message) else {
            return
        }
        String(decoding: json, as: UTF8.self).withCString { callback?(question, $0) }
    }

    @discardableResult
    private func end(_ question: Int64) -> Task<Void, Never>? {
        lock.lock()
        defer { lock.unlock() }
        return questions.removeValue(forKey: question)
    }
}

@_cdecl("watchious_model_set_callback")
public func watchiousModelSetCallback(_ callback: @escaping WatchiousModelCallback) {
    WatchiousModel.shared.setCallback(callback)
}

// The numbers are in AppleModel.cs too.
@_cdecl("watchious_model_status")
public func watchiousModelStatus() -> Int32 {
    switch PrivateCloudComputeLanguageModel().availability {
    case .available:
        return 0
    case .unavailable(.deviceNotEligible):
        return 1
    case .unavailable:
        return 2
    }
}

// 1 when only a few questions are left, and 2 when none is. A date that isn't known is -1.
@_cdecl("watchious_model_quota")
public func watchiousModelQuota(_ resetsAt: UnsafeMutablePointer<Double>, _ canBeRaised: UnsafeMutablePointer<Int32>) -> Int32 {
    let quota = PrivateCloudComputeLanguageModel().quotaUsage
    resetsAt.pointee = quota.resetDate?.timeIntervalSince1970 ?? -1
    canBeRaised.pointee = quota.limitIncreaseSuggestion == nil ? 0 : 1
    switch quota.status {
    case .limitReached:
        return 2
    case .belowLimit(let usage):
        return usage.isApproachingLimit ? 1 : 0
    @unknown default:
        return quota.isLimitReached ? 2 : 0
    }
}

@_cdecl("watchious_model_show_quota_options")
public func watchiousModelShowQuotaOptions() {
    DispatchQueue.main.async {
        PrivateCloudComputeLanguageModel().quotaUsage.limitIncreaseSuggestion?.show()
    }
}

@_cdecl("watchious_model_ask")
public func watchiousModelAsk(_ request: UnsafePointer<CChar>, _ question: Int64) {
    WatchiousModel.shared.ask(String(cString: request), question: question, model: PrivateCloudComputeLanguageModel())
}

@_cdecl("watchious_model_cancel")
public func watchiousModelCancel(_ question: Int64) {
    WatchiousModel.shared.cancel(question)
}
