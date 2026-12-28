import AuthenticationServices
import Foundation

// A server's sign-in page behind IWebAuthenticator. It completes its C# call through the token: 1 when there is an address to take, 0
// when the user closed the page, and -1 when the watch can't show it. C# shows one page at a time.
final class WatchiousWebAuthentication: @unchecked Sendable {
    static let shared = WatchiousWebAuthentication()

    private let lock = NSLock()
    private var answer = ""
    @MainActor private var session: ASWebAuthenticationSession?

    @MainActor
    func start(url: URL, callback: ASWebAuthenticationSession.Callback, isEphemeral: Bool, token: Int64) {
        let session = ASWebAuthenticationSession(url: url, callback: callback) { address, error in
            if let address {
                self.complete(token, 1, address.absoluteString)
            } else if (error as? ASWebAuthenticationSessionError)?.code == .canceledLogin {
                self.complete(token, 0, "")
            } else {
                self.complete(token, -1, error?.localizedDescription ?? "It ended without an answer.")
            }
        }
        session.prefersEphemeralWebBrowserSession = isEphemeral
        self.session = session
        if !session.start() {
            complete(token, -1, "It didn't start.")
        }
    }

    @MainActor
    func stop() {
        session?.cancel()
        session = nil
    }

    func lastAnswer() -> String {
        lock.lock()
        defer { lock.unlock() }
        return answer
    }

    private func complete(_ token: Int64, _ result: Int32, _ answer: String) {
        lock.lock()
        self.answer = answer
        lock.unlock()
        WatchiousEssentialsCallbacks.shared.complete(token, result)
    }
}

// An https address needs its host among the app's associated domains, any other scheme needs nothing.
@_cdecl("watchious_web_authentication_start")
public func watchiousWebAuthenticationStart(
    _ url: UnsafePointer<CChar>, _ scheme: UnsafePointer<CChar>, _ host: UnsafePointer<CChar>, _ path: UnsafePointer<CChar>, _ isEphemeral: Int32, _ token: Int64
) {
    let page = URL(string: String(cString: url))!
    let scheme = String(cString: scheme)
    let callback: ASWebAuthenticationSession.Callback =
        scheme == "https" ? .https(host: String(cString: host), path: String(cString: path)) : .customScheme(scheme)
    DispatchQueue.main.async {
        WatchiousWebAuthentication.shared.start(url: page, callback: callback, isEphemeral: isEphemeral != 0, token: token)
    }
}

@_cdecl("watchious_web_authentication_stop")
public func watchiousWebAuthenticationStop() {
    DispatchQueue.main.async {
        WatchiousWebAuthentication.shared.stop()
    }
}

// The address or what went wrong, from strdup, which C# frees.
@_cdecl("watchious_web_authentication_answer")
public func watchiousWebAuthenticationAnswer() -> UnsafeMutablePointer<CChar>? {
    strdup(WatchiousWebAuthentication.shared.lastAnswer())
}
