import CoreGraphics
import Foundation
import FoundationModels

// What Apple's session does with tools, schemas and pictures. The model is a made-up one, the session is the real one.
final class Script: @unchecked Sendable {
    static let shared = Script()
    let lock = NSLock()
    var steps: [String] = []
    func next() -> String { lock.withLock { steps.isEmpty ? "text:nothing left" : steps.removeFirst() } }
    func set(_ s: [String]) { lock.withLock { steps = s } }
}

func show(_ segments: [Transcript.Segment]) -> String {
    segments.map { segment in
        switch segment {
        case .text(let t): return "text(\(t.content))"
        case .structure(let s): return "structure(\(s.content.jsonString))"
        case .attachment(let a):
            if case .image(let image) = a.content { return "image(\(image.cgImage.width)x\(image.cgImage.height), \(a.label ?? "no label"))" }
            return "attachment"
        @unknown default: return "?"
        }
    }.joined(separator: " + ")
}
func show(_ entry: Transcript.Entry) -> String {
    switch entry {
    case .instructions(let i): return "instructions[\(show(i.segments))] tools \(i.toolDefinitions.map(\.name))"
    case .prompt(let p): return "prompt[\(show(p.segments))] format \(p.responseFormat?.name ?? "none")"
    case .toolCalls(let c): return "toolCalls\(c.map { "(\($0.id) \($0.toolName) \($0.arguments.jsonString))" })"
    case .toolOutput(let o): return "toolOutput(\(o.id) \(o.toolName) \(show(o.segments)))"
    case .response(let r): return "response[\(show(r.segments))]"
    case .reasoning(let r): return "reasoning[\(show(r.segments))]"
    default: return "another"
    }
}
func show(_ entries: some Sequence<Transcript.Entry>) -> String { entries.map { "      " + show($0) }.joined(separator: "\n") }

struct FakeModel: LanguageModel {
    struct Executor: LanguageModelExecutor {
        typealias Model = FakeModel
        struct Configuration: Hashable, Sendable {}
        init(configuration: Configuration) {}
        func respond(to request: LanguageModelExecutorGenerationRequest, model: FakeModel, streamingInto channel: LanguageModelExecutorGenerationChannel) async throws {
            print("   MODEL gets, tools \(request.enabledToolDefinitions.map(\.name)), mode \(String(describing: request.generationOptions.toolCallingMode?.kind)), schema \(request.schema?.name ?? "none"), includes \(String(describing: request.contextOptions.includeSchemaInPrompt)), options \(request.generationOptions) \(String(describing: request.contextOptions.reasoningLevel)):\n\(show(request.transcript))")
            let step = Script.shared.next()
            print("   MODEL does \(step)"); defer { print("   MODEL has ended, cancelled \(Task.isCancelled)") }
            for part in step.components(separatedBy: "|") {
                let fields = part.split(separator: ":", maxSplits: 1).map(String.init)
                switch fields[0] {
                case "text": await channel.send(.response(action: .appendText(fields[1], tokenCount: 1)))
                case "call":
                    let call = fields[1].split(separator: "~", maxSplits: 2).map(String.init)
                    for piece in stride(from: 0, to: call[2].count, by: 8) {
                        let start = call[2].index(call[2].startIndex, offsetBy: piece)
                        let end = call[2].index(start, offsetBy: 8, limitedBy: call[2].endIndex) ?? call[2].endIndex
                        await channel.send(.toolCalls(entryID: "calls", action: .toolCall(id: call[0], name: call[1], action: .appendArguments(String(call[2][start..<end]), tokenCount: 1))))
                    }
                case "sleep": try await Task.sleep(for: .milliseconds(400))
                case "usage": await channel.send(.response(action: .updateUsage(input: .init(totalTokenCount: 12, cachedTokenCount: 4), output: .init(totalTokenCount: 5, reasoningTokenCount: 2))))
                case "toolusage": await channel.send(.toolCalls(entryID: "calls", action: .updateUsage(input: .init(totalTokenCount: 20, cachedTokenCount: 6), output: .init(totalTokenCount: 7, reasoningTokenCount: 3))))
                default: break
                }
            }
        }
    }
    var capabilities = LanguageModelCapabilities([.reasoning, .toolCalling, .guidedGeneration, .vision])
    let executorConfiguration = Executor.Configuration()
}

struct Called: Error { let name: String }
struct AppTool: Tool {
    let name: String
    let description: String
    let parameters: GenerationSchema
    let throwsAfter: Int?
    func call(arguments: GeneratedContent) async throws -> String {
        print("   TOOL \(name) called with \(arguments.jsonString)")
        guard let throwsAfter else { return "the result of \(name)" }
        if throwsAfter > 0 { try? await Task.sleep(for: .milliseconds(throwsAfter)); print("   TOOL \(name) throws, cancelled: \(Task.isCancelled)") }
        throw Called(name: name)
    }
}

func schema(_ name: String, _ properties: [(String, any Generable.Type)]) throws -> GenerationSchema {
    let list = properties.map { property in
        property.1 == Int.self ? DynamicGenerationSchema.Property(name: property.0, schema: .init(type: Int.self))
            : DynamicGenerationSchema.Property(name: property.0, schema: .init(type: String.self), isOptional: property.0.hasPrefix("maybe"))
    }
    return try GenerationSchema(root: DynamicGenerationSchema(name: name, properties: list), dependencies: [])
}

func run<C>(_ session: LanguageModelSession, _ stream: LanguageModelSession.ResponseStream<C>) async {
    do {
        for try await snapshot in stream {
            print("   SNAPSHOT complete \(snapshot.rawContent.isComplete) raw \(snapshot.rawContent.jsonString) entries:\n\(show(snapshot.transcriptEntries))")
        }
        print("   ENDED")
    } catch {
        print("   ERROR \(type(of: error)) \(String(reflecting: error).prefix(600))")
    }
    print("   USAGE in \(session.usage.input.totalTokenCount)/\(session.usage.input.cachedTokenCount) out \(session.usage.output.totalTokenCount)/\(session.usage.output.reasoningTokenCount)")
    print("   SESSION's transcript:\n\(show(session.transcript))")
}

func text(_ text: String) -> Transcript.Segment { .text(Transcript.TextSegment(content: text)) }

let city = try schema("city", [("city", String.self), ("maybeDays", String.self)])
let nothing = try schema("nothing", [])
let two = #"call:a1~weather~{"city": "Žilina"}|call:a2~battery~{}|toolusage:"#
func tools(_ throwsAfter: Int?) -> [any Tool] {
    [AppTool(name: "weather", description: "The weather", parameters: city, throwsAfter: throwsAfter), AppTool(name: "battery", description: "The battery", parameters: nothing, throwsAfter: throwsAfter)]
}
func start() -> Transcript { Transcript(entries: [.instructions(.init(segments: [text("Be short.")], toolDefinitions: []))]) }

let slow = #"call:a1~weather~{"city": "Žilina"}|sleep:|sleep:|sleep:|call:a2~battery~{}|sleep:|toolusage:"#
func keep(_ tools: [any Tool]) -> some LanguageModelSession.DynamicProfile {
    LanguageModelSession.Profile { Instructions("Be short."); tools }.model(FakeModel()).transcriptErrorHandlingPolicy(.preserveTranscript)
}
print("== 1 a slow model, the tools throw at once"); Script.shared.set(["text:Let me see. |sleep:|" + slow])
do { let s = LanguageModelSession(profile: keep(tools(0))); await run(s, s.streamResponse(to: "How is it?")) }
print("== 2 the same call twice, and one tool that isn't there"); Script.shared.set([#"call:a1~weather~{"city": "A"}|sleep:|call:a2~weather~{"city": "B"}|sleep:|text: and more|sleep:|toolusage:"#])
do { let s = LanguageModelSession(profile: keep(tools(0))); await run(s, s.streamResponse(to: "How is it?")) }
print("== 3 no instructions, no tools"); Script.shared.set(["text:one|sleep:|text: two|usage:"])
do {
    let none: [any Tool] = []
    let s = LanguageModelSession(profile: LanguageModelSession.Profile { none }.model(FakeModel()), history: [.prompt(.init(segments: [text("a")])), .response(.init(segments: [text("b")]))])
    await run(s, s.streamResponse(to: "c"))
}
print("== 4 options reach the model with a profile"); Script.shared.set(["text:one"])
do {
    let s = LanguageModelSession(profile: keep(tools(0)))
    await run(s, s.streamResponse(to: "c", options: GenerationOptions(samplingMode: .random(top: 3, seed: 7), temperature: 0.5, maximumResponseTokens: 40, toolCallingMode: .required), contextOptions: ContextOptions(reasoningLevel: .deep)))
}
print("== 5 a tool that can not be called"); Script.shared.set([#"call:a1~weather~{"city": "A"}"#])
do { let s = LanguageModelSession(profile: keep(tools(0))); await run(s, s.streamResponse(to: "c", options: GenerationOptions(toolCallingMode: .disallowed))) }
print("== the end")
