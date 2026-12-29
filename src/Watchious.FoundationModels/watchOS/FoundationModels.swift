import Foundation
import FoundationModels
import ImageIO
import Synchronization

// Apple's Foundation Models framework for Watchious.FoundationModels (watchOS/AppleModel.cs).

// The number of the question, and a WatchiousModelMessage as JSON.
public typealias WatchiousModelCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void

// ModelRequest in C#.
struct WatchiousModelRequest: Decodable {
    struct Turn: Decodable {
        // The names are in ModelRequest.cs too.
        enum Kind: String, Decodable {
            case user = "User"
            case answer = "Answer"
            case thought = "Thought"
            case call = "Call"
            case result = "Result"
        }

        let kind: Kind
        let text: String
        let contents: [WatchiousModelContent]?
        let callId: String?
        let function: String?
        let signature: String?
    }

    let instructions: String
    let history: [Turn]
    let prompt: Turn?
    let tools: [WatchiousModelTool]?
    let answer: WatchiousModelSchema?
    let toolMode: String?
    let temperature: Double?
    let maximumTokens: Int?
    let topK: Int?
    let topP: Double?
    let seed: Int64?
    let reasoning: String?

    func makeSession(model: some LanguageModel, onCall: @escaping @Sendable () -> Void) throws -> LanguageModelSession {
        let tools: [any Tool] = try (tools ?? []).map { try WatchiousTool($0, onCall: onCall) }
        let profile = LanguageModelSession.Profile {
            if !instructions.isEmpty {
                Instructions(instructions)
            }
            tools
        }
        .model(model)
        // The calls are in it when a tool has ended the answer.
        .transcriptErrorHandlingPolicy(.preserveTranscript)
        // The session only answers a prompt. Without one in the request it is empty, and the model goes on from the results of its calls.
        // The question before them says then how to answer, as it does when the framework itself calls tools.
        .historyTransform { entries in
            guard case .prompt(let empty)? = entries.last, empty.segments.isEmpty else {
                return entries
            }
            var entries = Array(entries.dropLast())
            for index in entries.indices.reversed() {
                if case .prompt(var question) = entries[index] {
                    question.options = empty.options
                    question.contextOptions = empty.contextOptions
                    question.responseFormat = empty.responseFormat
                    entries[index] = .prompt(question)
                    break
                }
            }
            return entries
        }
        return LanguageModelSession(profile: profile, history: try makeHistory())
    }

    func makePrompt() throws -> Prompt {
        try Prompt {
            if let prompt {
                if let contents = prompt.contents {
                    for content in contents {
                        try content.makePrompt()
                    }
                } else {
                    prompt.text
                }
            }
        }
    }

    var generationOptions: GenerationOptions {
        let mode: GenerationOptions.ToolCallingMode? = switch toolMode {
        case "required": .required
        case "disallowed": .disallowed
        default: nil
        }
        return GenerationOptions(samplingMode: samplingMode, temperature: temperature, maximumResponseTokens: maximumTokens, toolCallingMode: mode)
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

    private func makeHistory() throws -> [Transcript.Entry] {
        var entries: [Transcript.Entry] = []
        for turn in history {
            let segments = try turn.contents?.map { try $0.makeSegment() } ?? [Self.segment(turn.text)]
            switch turn.kind {
            case .user:
                entries.append(.prompt(Transcript.Prompt(segments: segments)))
            case .answer:
                entries.append(.response(Transcript.Response(segments: segments)))
            case .thought:
                let signature = turn.signature.flatMap { Data(base64Encoded: $0) }
                entries.append(.reasoning(Transcript.Reasoning(segments: segments, signature: signature)))
            case .call:
                let call = Transcript.ToolCall(
                    id: turn.callId ?? "", toolName: turn.function ?? "", arguments: try GeneratedContent(json: turn.text))
                // Those of one answer are one entry.
                if case .toolCalls(let calls)? = entries.last {
                    entries[entries.count - 1] = .toolCalls(Transcript.ToolCalls(id: calls.id, calls + [call]))
                } else {
                    entries.append(.toolCalls(Transcript.ToolCalls([call])))
                }
            case .result:
                entries.append(.toolOutput(Transcript.ToolOutput(id: turn.callId ?? "", toolName: turn.function ?? "", segments: segments)))
            }
        }
        return entries
    }

    fileprivate static func segment(_ text: String) -> Transcript.Segment {
        .text(Transcript.TextSegment(content: text))
    }
}

// ModelContent in C#.
struct WatchiousModelContent: Decodable {
    struct UnreadablePicture: Error, CustomDebugStringConvertible {
        let debugDescription = "watchOS can't read a picture of the question. It has to be a file such as a JPEG, PNG or HEIC."
    }

    let text: String?
    let picture: Data?
    let name: String?

    func makePrompt() throws -> Prompt {
        guard let picture else {
            return Prompt(text ?? "")
        }
        let (image, orientation) = try Self.read(picture)
        let attachment = Attachment(image, orientation: orientation)
        return Prompt(name.map { attachment.label($0) } ?? attachment)
    }

    func makeSegment() throws -> Transcript.Segment {
        guard let picture else {
            return WatchiousModelRequest.segment(text ?? "")
        }
        let (image, orientation) = try Self.read(picture)
        return .attachment(Transcript.AttachmentSegment(content: .image(Transcript.ImageAttachment(image, orientation: orientation)), label: name))
    }

    // A photo says itself how the camera was held.
    private static func read(_ picture: Data) throws -> (CGImage, CGImagePropertyOrientation?) {
        guard let source = CGImageSourceCreateWithData(picture as CFData, nil),
              let image = CGImageSourceCreateImageAtIndex(source, CGImageSourceGetPrimaryImageIndex(source), nil) else {
            throw UnreadablePicture()
        }
        let properties = CGImageSourceCopyPropertiesAtIndex(source, CGImageSourceGetPrimaryImageIndex(source), nil) as? [CFString: Any]
        let orientation = (properties?[kCGImagePropertyOrientation] as? UInt32).flatMap(CGImagePropertyOrientation.init(rawValue:))
        return (image, orientation)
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

    struct Call: Encodable {
        let id: String
        let function: String
        let arguments: String
    }

    struct Thought: Encodable {
        let text: String
        let signature: String?
    }

    var text: String?
    var usage: Usage?
    var calls: [Call]?
    var thoughts: [Thought]?
    var isRefused = false
    // The name of a PrivateCloudComputeError.
    var error: String?
    var reason: String?
    var resetsAt: Double?

    init(text: String) {
        self.text = text
    }

    init(usage: LanguageModelSession.Usage, text: String? = nil) {
        self.text = text
        self.usage = Usage(
            input: usage.input.totalTokenCount,
            cachedInput: usage.input.cachedTokenCount,
            output: usage.output.totalTokenCount,
            reasoning: usage.output.reasoningTokenCount)
    }

    // The model's calls are in the session's transcript, after the prompt. It can say something before them and after them.
    init(callsOf session: LanguageModelSession) {
        self.init(usage: session.usage)
        var calls: [Call] = []
        var thoughts: [Thought] = []
        for entry in session.transcript {
            switch entry {
            case .prompt:
                calls = []
                thoughts = []
            case .reasoning(let reasoning):
                thoughts.append(Thought(text: Self.text(of: reasoning.segments), signature: reasoning.signature?.base64EncodedString()))
            case .toolCalls(let toolCalls):
                calls += toolCalls.map { Call(id: $0.id, function: $0.toolName, arguments: $0.arguments.jsonString) }
            default:
                break
            }
        }
        self.calls = calls
        self.thoughts = thoughts.isEmpty ? nil : thoughts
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

    private static func text(of segments: [Transcript.Segment]) -> String {
        segments.map { segment in
            if case .text(let text) = segment {
                return text.content
            }
            return ""
        }.joined()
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
            let hasCalled = Mutex(false)
            let session = try request.makeSession(model: model) { hasCalled.withLock { $0 = true } }
            do {
                let prompt = try request.makePrompt()
                let options = request.generationOptions
                var json: String?
                if let schema = try request.answer?.makeSchema() {
                    var context = request.contextOptions
                    context.includeSchemaInPrompt = true
                    // The order of its properties changes from one part to the next, so only the whole answer is of use.
                    json = try await session.respond(to: prompt, schema: schema, options: options, contextOptions: context).content.jsonString
                } else {
                    for try await answer in session.streamResponse(to: prompt, options: options, contextOptions: request.contextOptions) {
                        send(WatchiousModelMessage(text: answer.content), question)
                    }
                }
                // The session is new for each question, so it is the usage of this one.
                send(WatchiousModelMessage(usage: session.usage, text: json), question)
            } catch {
                guard hasCalled.withLock({ $0 }) else {
                    throw error
                }
                send(WatchiousModelMessage(callsOf: session), question)
            }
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
