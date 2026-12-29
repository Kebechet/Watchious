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
            print("   MODEL gets, tools \(request.enabledToolDefinitions.map(\.name)), mode \(String(describing: request.generationOptions.toolCallingMode?.kind)), schema \(request.schema?.name ?? "none"), includes \(String(describing: request.contextOptions.includeSchemaInPrompt)):\n\(show(request.transcript))")
            let step = Script.shared.next()
            print("   MODEL does \(step)")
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

print("== 1 two calls, the tools answer"); Script.shared.set(["text:Let me see. |" + two, "text:done|usage:"])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(nil), transcript: start()); await run(s, s.streamResponse(to: "How is it?")) }
print("== 2 two calls, the tools throw at once"); Script.shared.set(["text:Let me see. |" + two])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "How is it?")) }
print("== 3 two calls, the tools throw later"); Script.shared.set([two])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(500), transcript: start()); await run(s, s.streamResponse(to: "How is it?")) }

func profile(_ tools: [any Tool], _ schema: String = "") -> some LanguageModelSession.DynamicProfile {
    LanguageModelSession.Profile { Instructions("Be short."); tools }.model(FakeModel()).transcriptErrorHandlingPolicy(.preserveTranscript)
}
print("== 4 as 2 with a profile that keeps the transcript"); Script.shared.set(["text:Let me see. |" + two])
do { let s = LanguageModelSession(profile: profile(tools(0))); await run(s, s.streamResponse(to: "How is it?")) }
print("== 5 as 4 with onToolCall that throws"); Script.shared.set([two])
do {
    let s = LanguageModelSession(profile: profile(tools(nil)).onToolCall { call in print("   ONTOOLCALL \(call.id) \(call.toolName) \(call.arguments.jsonString)"); throw Called(name: call.toolName) })
    await run(s, s.streamResponse(to: "How is it?"))
}

let calls = Transcript.Entry.toolCalls(.init([
    .init(id: "a1", toolName: "weather", arguments: try GeneratedContent(json: #"{"city":"Žilina"}"#)), .init(id: "a2", toolName: "battery", arguments: try GeneratedContent(json: "{}"))]))
let history: [Transcript.Entry] = [.prompt(.init(segments: [text("How is it?")])), calls,
    .toolOutput(.init(id: "a1", toolName: "weather", segments: [text("sunny")])), .toolOutput(.init(id: "a2", toolName: "battery", segments: [text("80")]))]
let withTools = Transcript.Entry.instructions(.init(segments: [text("Be short.")], toolDefinitions: tools(0).map { Transcript.ToolDefinition(name: $0.name, description: $0.description, parameters: $0.parameters) }))
let empty: Prompt? = nil
print("== 6 goes on with an empty prompt"); Script.shared.set(["text:Sunny, 80 %.|usage:"])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: Transcript(entries: [withTools] + history)); await run(s, s.streamResponse { if let empty { empty } }) }
print("== 7 goes on with an empty text"); Script.shared.set(["text:Sunny, 80 %.|usage:"])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: Transcript(entries: [withTools] + history)); await run(s, s.streamResponse(to: "")) }
print("== 8 goes on, the profile drops the last prompt"); Script.shared.set(["text:Sunny, 80 %.|usage:"])
do {
    let s = LanguageModelSession(profile: profile(tools(0)).historyTransform { entries in
        print("   TRANSFORM of\n\(show(entries))")
        guard case .prompt? = entries.last else { return entries }
        return Array(entries.dropLast())
    }, history: history)
    await run(s, s.streamResponse { if let empty { empty } })
}
print("== 9 as 8, and the model calls again"); Script.shared.set([#"call:b1~weather~{"city": "Brno"}|toolusage:"#])
do {
    let s = LanguageModelSession(profile: profile(tools(0)).historyTransform { entries in
        guard case .prompt? = entries.last else { return entries }
        return Array(entries.dropLast())
    }, history: history)
    await run(s, s.streamResponse { if let empty { empty } })
}
print("== 10 required and disallowed"); Script.shared.set(["text:one"])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "How is it?", options: GenerationOptions(toolCallingMode: .required))) }
Script.shared.set(["text:one"])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "How is it?", options: GenerationOptions(toolCallingMode: .disallowed))) }
print("== 11 wrong arguments, an unknown tool"); Script.shared.set([#"call:a1~weather~{"town": 5}"#])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "How is it?")) }
Script.shared.set([#"call:a1~nobody~{"town": 5}"#])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "How is it?")) }
print("== 12 an answer in JSON"); Script.shared.set([#"text:{"name": "An|sleep:|text:na", "age|sleep:|text:": 30}|usage:"#])
let person = try schema("Person", [("name", String.self), ("age", Int.self)])
do { let s = LanguageModelSession(model: FakeModel(), transcript: start()); await run(s, s.streamResponse(to: "Who?", schema: person)) }
print("== 13 an answer that isn't the JSON"); Script.shared.set(["text:I don't know"])
do { let s = LanguageModelSession(model: FakeModel(), transcript: start()); await run(s, s.streamResponse(to: "Who?", schema: person)) }
Script.shared.set([#"text:{"name": 5}"#])
do { let s = LanguageModelSession(model: FakeModel(), transcript: start()); await run(s, s.streamResponse(to: "Who?", schema: person)) }
print("== 14 tools and JSON, then on with the results"); Script.shared.set([two])
do { let s = LanguageModelSession(model: FakeModel(), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "Who?", schema: person)) }
Script.shared.set([#"text:{"name": "Anna", "age": 30}|usage:"#])
do {
    let s = LanguageModelSession(profile: profile(tools(0)).historyTransform { entries in
        guard case .prompt? = entries.last else { return entries }
        return Array(entries.dropLast())
    }, history: history)
    await run(s, s.streamResponse(schema: person) { if let empty { empty } })
}
print("== 15 pictures"); Script.shared.set(["text:a square"])
let context = CGContext(data: nil, width: 30, height: 20, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
let picture = context.makeImage()!
do {
    let before = Transcript(entries: [.prompt(.init(segments: [text("Look"), .attachment(.init(content: .image(.init(picture)), label: "first"))])), .response(.init(segments: [text("Yes")]))])
    let s = LanguageModelSession(model: FakeModel(), transcript: before)
    let parts: [Prompt] = [Prompt { "What is" }, Prompt { Attachment(picture) }, Prompt { "this?" }]
    await run(s, s.streamResponse { for part in parts { part } })
}
print("== 16 a model that can do nothing"); Script.shared.set(["text:one", "text:one", "text:one"])
do { let s = LanguageModelSession(model: FakeModel(capabilities: .init([])), tools: tools(0), transcript: start()); await run(s, s.streamResponse(to: "Tools?")) }
do { let s = LanguageModelSession(model: FakeModel(capabilities: .init([])), transcript: start()); await run(s, s.streamResponse(to: "JSON?", schema: person)) }
do { let s = LanguageModelSession(model: FakeModel(capabilities: .init([])), transcript: start()); await run(s, s.streamResponse { "Picture?"; Attachment(picture) }) }
print("== 17 going on without history's transform when the last entry is a tool output and the answer is a call again, twice"); Script.shared.set([two])
do {
    let s = LanguageModelSession(profile: profile(tools(300)))
    let task = Task { await run(s, s.streamResponse(to: "How is it?")) }
    try? await Task.sleep(for: .milliseconds(150)); print("   MEANWHILE the session has\n\(show(s.transcript))"); await task.value
}
print("== the end")
