import Foundation
import WatchKit

// The watch's own text input behind ISpeechToText. It completes its C# call through the token: 1 when there is a text to take, 0 when
// the user went back, and -1 when no page is on the screen. C# asks one question at a time.
final class WatchiousSpeechToText: @unchecked Sendable {
    static let shared = WatchiousSpeechToText()

    private let lock = NSLock()
    private var text: String?
    @MainActor private var token: Int64?

    @MainActor
    func listen(suggestions: [String], token: Int64) {
        let visible = WKApplication.shared().visibleInterfaceController
        let root = WKApplication.shared().rootInterfaceController
        hostLog.error("PROBEASK visible \(visible.map { String(describing: type(of: $0)) } ?? "none", privacy: .public) root \(root.map { String(describing: type(of: $0)) } ?? "none", privacy: .public)")
        guard let controller = visible ?? root else {
            WatchiousEssentialsCallbacks.shared.complete(token, -1)
            return
        }
        self.token = token
        controller.presentTextInputController(withSuggestions: suggestions.isEmpty ? nil : suggestions, allowedInputMode: .plain) { answers in
            // The answer to a question that was cancelled.
            guard self.token == token else {
                return
            }
            self.token = nil
            hostLog.error("PROBEANSWER \(String(describing: answers), privacy: .public)")
            let text = answers?.first as? String
            self.keep(text)
            WatchiousEssentialsCallbacks.shared.complete(token, text == nil ? 0 : 1)
        }
    }

    @MainActor
    func stop() {
        token = nil
        WKApplication.shared().visibleInterfaceController?.dismissTextInputController()
    }

    func takeText() -> String? {
        lock.lock()
        defer { lock.unlock() }
        return text
    }

    private func keep(_ text: String?) {
        lock.lock()
        self.text = text
        lock.unlock()
    }
}

// The suggestions are a JSON array of texts.
@_cdecl("watchious_speech_to_text_listen")
public func watchiousSpeechToTextListen(_ suggestions: UnsafePointer<CChar>, _ token: Int64) {
    let texts = (try? JSONDecoder().decode([String].self, from: Data(String(cString: suggestions).utf8))) ?? []
    DispatchQueue.main.async {
        WatchiousSpeechToText.shared.listen(suggestions: texts, token: token)
    }
}

@_cdecl("watchious_speech_to_text_stop")
public func watchiousSpeechToTextStop() {
    DispatchQueue.main.async {
        WatchiousSpeechToText.shared.stop()
    }
}

// What the user said, from strdup, which C# frees.
@_cdecl("watchious_speech_to_text_text")
public func watchiousSpeechToTextText() -> UnsafeMutablePointer<CChar>? {
    WatchiousSpeechToText.shared.takeText().flatMap { strdup($0) }
}
