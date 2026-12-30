import Foundation

// ASWebAuthenticationSession and ASWebAuthenticationSessionCallback, with the names of Apple's headers. With an import of
// AuthenticationServices every app would load it at each start, and thirty other libraries with it, but few apps show the page:
// https://github.com/Kebechet/Watchious/issues/496
@objc protocol WatchiousWebAuthenticationSession {
    @objc(initWithURL:callback:completionHandler:)
    init(url: URL, callback: AnyObject, completionHandler: @escaping (URL?, (any Error)?) -> Void)
    @objc var prefersEphemeralWebBrowserSession: Bool { get set }
    @objc var canStart: Bool { get }
    @objc func start() -> Bool
    @objc func cancel()
}

@objc private protocol WatchiousWebAuthenticationCallback {
    @objc(callbackWithCustomScheme:) static func customScheme(_ scheme: String) -> AnyObject
    @objc(callbackWithHTTPSHost:path:) static func https(host: String, path: String) -> AnyObject
}

// A server's sign-in page behind IWebAuthenticator. It completes its C# call through the token: 1 when there is an address to take, 0
// when the user closed the page, and -1 when the watch can't show it. C# shows one page at a time.
final class WatchiousWebAuthentication: @unchecked Sendable {
    static let shared = WatchiousWebAuthentication()

    private let lock = NSLock()
    private var answer = ""
    @MainActor private var session: (any WatchiousWebAuthenticationSession)?

    private nonisolated(unsafe) static let library = dlopen("/System/Library/Frameworks/AuthenticationServices.framework/AuthenticationServices", RTLD_LAZY)

    // An https address needs its host among the app's associated domains, any other scheme needs nothing.
    @MainActor
    static func createSession(
        url: URL, scheme: String, host: String, path: String, completionHandler: @escaping (URL?, (any Error)?) -> Void
    ) -> (any WatchiousWebAuthenticationSession)? {
        guard library != nil,
              let sessionClass = NSClassFromString("ASWebAuthenticationSession"),
              let callbackClass = NSClassFromString("ASWebAuthenticationSessionCallback")
        else {
            return nil
        }
        let callbackType = unsafeBitCast(callbackClass, to: (any WatchiousWebAuthenticationCallback.Type).self)
        let sessionType = unsafeBitCast(sessionClass, to: (any WatchiousWebAuthenticationSession.Type).self)
        let callback = scheme == "https" ? callbackType.https(host: host, path: path) : callbackType.customScheme(scheme)
        return sessionType.init(url: url, callback: callback, completionHandler: completionHandler)
    }

    static func isClosedByUser(_ error: (any Error)?) -> Bool {
        let error = error as NSError?
        let domain = dlsym(library, "ASWebAuthenticationSessionErrorDomain")?.assumingMemoryBound(to: NSString.self).pointee
        // ASWebAuthenticationSessionErrorCodeCanceledLogin
        return error != nil && error?.domain == domain as String? && error?.code == 1
    }

    @MainActor
    func start(url: URL, scheme: String, host: String, path: String, isEphemeral: Bool, token: Int64) {
        let session = Self.createSession(url: url, scheme: scheme, host: host, path: path) { address, error in
            if let address {
                self.complete(token, 1, address.absoluteString)
            } else if Self.isClosedByUser(error) {
                self.complete(token, 0, "")
            } else {
                self.complete(token, -1, error?.localizedDescription ?? "It ended without an answer.")
            }
        }
        guard let session else {
            complete(token, -1, "This watchOS doesn't have it.")
            return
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

@_cdecl("watchious_web_authentication_start")
public func watchiousWebAuthenticationStart(
    _ url: UnsafePointer<CChar>, _ scheme: UnsafePointer<CChar>, _ host: UnsafePointer<CChar>, _ path: UnsafePointer<CChar>, _ isEphemeral: Int32, _ token: Int64
) {
    let page = URL(string: String(cString: url))!
    let scheme = String(cString: scheme)
    let host = String(cString: host)
    let path = String(cString: path)
    DispatchQueue.main.async {
        WatchiousWebAuthentication.shared.start(url: page, scheme: scheme, host: host, path: path, isEphemeral: isEphemeral != 0, token: token)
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
