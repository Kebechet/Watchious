import AppIntents
import Foundation

// For AppleAppIntents.cs, which runs the app's intents in C#. The intents themselves are in a file that the build writes from the project's
// WatchiousAppIntent items (AppIntentFiles.cs).

private typealias RequestCallback = @convention(c) (Int64, UnsafePointer<CChar>?) -> Void

private struct Answer: Decodable {
    var dialog: String?
    var route: String?
    var error: String?
    var isCancelled: Bool?
}

private struct AppIntentFailure: Error, CustomLocalizedStringResourceConvertible {
    let message: String

    var localizedStringResource: LocalizedStringResource { "\(message)" }
}

@MainActor
func performWatchiousAppIntent(_ id: String) async throws -> some IntentResult & ProvidesDialog {
    let answer = try await AppIntentRequests.shared.perform(id)
    if answer.isCancelled == true {
        throw CancellationError()
    }
    if let error = answer.error {
        throw AppIntentFailure(message: error)
    }
    if let route = answer.route {
        watchious_open_route(route)
    }
    // An intent without words says nothing.
    var result = IntentResultContainer<Never, Never, Never, IntentDialog>.result(dialog: "\(answer.dialog ?? "")")
    if answer.dialog == nil {
        result.dialog = nil
    }
    return result
}

@MainActor
private final class AppIntentRequests {
    static let shared = AppIntentRequests()

    private var callback: RequestCallback?
    private var waiting: [Int64: CheckedContinuation<Answer, Never>] = [:]
    private var lastToken: Int64 = 0

    func listen(_ callback: @escaping RequestCallback) {
        self.callback = callback
    }

    func perform(_ id: String) async throws -> Answer {
        let callback = try await waitForApp()
        lastToken += 1
        let token = lastToken
        return await withTaskCancellationHandler {
            await withCheckedContinuation { continuation in
                waiting[token] = continuation
                id.withCString { callback(token, $0) }
            }
        } onCancel: {
            callback(token, nil)
        }
    }

    func finish(_ token: Int64, _ json: String) {
        let answer = (try? JSONDecoder().decode(Answer.self, from: Data(json.utf8))) ?? Answer()
        waiting.removeValue(forKey: token)?.resume(returning: answer)
    }

    // watchOS starts a closed app for the intent, and the app's C# services take a moment to start.
    private func waitForApp() async throws -> RequestCallback {
        for _ in 0..<200 {
            if let callback {
                return callback
            }
            try await Task.sleep(for: .milliseconds(100))
        }
        throw AppIntentFailure(message: "The app didn't start in time.")
    }
}

@_cdecl("watchious_app_intents_listen")
public func listenForAppIntents(_ callback: @escaping @convention(c) (Int64, UnsafePointer<CChar>?) -> Void) {
    Task { @MainActor in
        AppIntentRequests.shared.listen(callback)
    }
}

@_cdecl("watchious_app_intents_answer")
public func answerAppIntent(_ token: Int64, _ json: UnsafePointer<CChar>) {
    let json = String(cString: json)
    Task { @MainActor in
        AppIntentRequests.shared.finish(token, json)
    }
}
