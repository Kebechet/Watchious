import AuthenticationServices
import SwiftUI
import WatchKit

// Sign in with Apple for Watchious.Authentication (watchOS/AppleAccount.cs), and Apple's button for it.

// The token of the question, and a WatchiousAppleAccountAnswer as JSON. The token 0 says that the user ended the app's access.
public typealias WatchiousAppleAccountCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void

// AppleAccountAnswer in C#.
struct WatchiousAppleAccountAnswer: Encodable {
    var user: WatchiousAppleUser?
    // The name of an AppleCredentialState.
    var credentialState = "NotFound"
    // The number of an ASAuthorizationError, or of another error.
    var error: Int?
    var message: String?
}

struct WatchiousAppleUser: Encodable {
    let id: String
    let idToken: String?
    let authorizationCode: String?
    let state: String?
    let email: String?
    let name: String?
    let givenName: String?
    let familyName: String?
    // The name of an AppleRealUserStatus.
    let realUserStatus: String

    init(_ credential: ASAuthorizationAppleIDCredential) {
        id = credential.user
        idToken = credential.identityToken.map { String(decoding: $0, as: UTF8.self) }
        authorizationCode = credential.authorizationCode.map { String(decoding: $0, as: UTF8.self) }
        state = credential.state
        email = credential.email
        // Without the name Apple gives empty parts.
        let name = credential.fullName.map { PersonNameComponentsFormatter().string(from: $0) }
        self.name = name?.isEmpty == false ? name : nil
        givenName = credential.fullName?.givenName
        familyName = credential.fullName?.familyName
        switch credential.realUserStatus {
        case .likelyReal:
            realUserStatus = "LikelyReal"
        case .unknown:
            realUserStatus = "Unknown"
        case .unsupported:
            realUserStatus = "Unsupported"
        @unknown default:
            realUserStatus = "Unknown"
        }
    }
}

final class WatchiousAppleAccount: @unchecked Sendable {
    static let shared = WatchiousAppleAccount()

    private let lock = NSLock()
    private var callback: WatchiousAppleAccountCallback?
    private var isListening = false
    // The controller keeps neither itself nor its delegate alive. C# shows one screen at a time.
    @MainActor private var signIn: WatchiousAppleSignIn?

    func listen(_ callback: @escaping WatchiousAppleAccountCallback) {
        lock.lock()
        defer { lock.unlock() }
        self.callback = callback
        guard !isListening else {
            return
        }
        isListening = true
        NotificationCenter.default.addObserver(
            forName: ASAuthorizationAppleIDProvider.credentialRevokedNotification, object: nil, queue: nil
        ) { _ in
            self.send("", token: 0)
        }
    }

    @MainActor
    func start(scopes: [ASAuthorization.Scope], nonce: String?, state: String?, token: Int64) {
        let request = ASAuthorizationAppleIDProvider().createRequest()
        request.requestedScopes = scopes
        request.nonce = nonce
        request.state = state
        let signIn = WatchiousAppleSignIn(request) { answer in
            self.signIn = nil
            self.answer(token, answer)
        }
        self.signIn = signIn
        signIn.start()
    }

    func readState(_ user: String, token: Int64) {
        ASAuthorizationAppleIDProvider().getCredentialState(forUserID: user) { state, error in
            // An unknown user comes with an error too, which says no more.
            if let error, state != .notFound {
                self.answer(token, Self.describe(error))
                return
            }
            let name: String
            switch state {
            case .authorized:
                name = "Authorized"
            case .revoked:
                name = "Revoked"
            case .transferred:
                name = "Transferred"
            case .notFound:
                name = "NotFound"
            @unknown default:
                name = "NotFound"
            }
            self.answer(token, WatchiousAppleAccountAnswer(credentialState: name))
        }
    }

    static func describe(_ error: any Error) -> WatchiousAppleAccountAnswer {
        WatchiousAppleAccountAnswer(error: (error as NSError).code, message: error.localizedDescription)
    }

    private func answer(_ token: Int64, _ answer: WatchiousAppleAccountAnswer) {
        let json = try? JSONEncoder().encode(answer)
        send(json.map { String(decoding: $0, as: UTF8.self) } ?? "{}", token: token)
    }

    private func send(_ json: String, token: Int64) {
        lock.lock()
        let callback = callback
        lock.unlock()
        json.withCString { callback?(token, $0) }
    }
}

@MainActor
final class WatchiousAppleSignIn: NSObject, ASAuthorizationControllerDelegate {
    private let controller: ASAuthorizationController
    private let onAnswer: (WatchiousAppleAccountAnswer) -> Void

    init(_ request: ASAuthorizationAppleIDRequest, onAnswer: @escaping (WatchiousAppleAccountAnswer) -> Void) {
        controller = ASAuthorizationController(authorizationRequests: [request])
        self.onAnswer = onAnswer
        super.init()
        controller.delegate = self
    }

    func start() {
        controller.performRequests()
    }

    func authorizationController(controller: ASAuthorizationController, didCompleteWithAuthorization authorization: ASAuthorization) {
        guard let credential = authorization.credential as? ASAuthorizationAppleIDCredential else {
            onAnswer(WatchiousAppleAccountAnswer(error: 0, message: "Apple answered with \(type(of: authorization.credential))."))
            return
        }
        onAnswer(WatchiousAppleAccountAnswer(user: WatchiousAppleUser(credential)))
    }

    func authorizationController(controller: ASAuthorizationController, didCompleteWithError error: any Error) {
        onAnswer(WatchiousAppleAccount.describe(error))
    }
}

@_cdecl("watchious_apple_sign_in_listen")
public func watchiousAppleSignInListen(_ callback: @escaping WatchiousAppleAccountCallback) {
    WatchiousAppleAccount.shared.listen(callback)
}

// An empty nonce or state is none.
@_cdecl("watchious_apple_sign_in_start")
public func watchiousAppleSignInStart(
    _ wantsName: Int32, _ wantsEmail: Int32, _ nonce: UnsafePointer<CChar>, _ state: UnsafePointer<CChar>, _ token: Int64
) {
    let scopes: [ASAuthorization.Scope] = (wantsName != 0 ? [.fullName] : []) + (wantsEmail != 0 ? [.email] : [])
    let nonce = String(cString: nonce)
    let state = String(cString: state)
    DispatchQueue.main.async {
        WatchiousAppleAccount.shared.start(
            scopes: scopes, nonce: nonce.isEmpty ? nil : nonce, state: state.isEmpty ? nil : state, token: token)
    }
}

@_cdecl("watchious_apple_sign_in_state")
public func watchiousAppleSignInState(_ user: UnsafePointer<CChar>, _ token: Int64) {
    WatchiousAppleAccount.shared.readState(String(cString: user), token: token)
}

// AppleSignInButton of C#: https://developer.apple.com/documentation/watchkit/wkinterfaceauthorizationappleidbutton. SwiftUI's own
// SignInWithAppleButton would start a sign-in itself.
enum WatchiousAuthenticationViews: WatchiousNativeViewSource {
    static func register() {
        WatchiousNativeViews.register("Watchious.AppleSignInButton") { view in
            WatchiousAppleSignInButton(view: view)
                // One element, to which the host adds the Description. WatchKit names its button after the method that it calls.
                .accessibilityElement(children: .ignore)
                .accessibilityAddTraits(.isButton)
                .accessibilityAction { view.dispatch("clicked") }
        }
    }
}

struct WatchiousAppleSignInButton: WKInterfaceObjectRepresentable {
    let view: WatchiousNativeView

    @MainActor
    final class Coordinator: NSObject {
        var view: WatchiousNativeView

        init(_ view: WatchiousNativeView) {
            self.view = view
        }

        @objc func tap() {
            view.dispatch("clicked")
        }
    }

    func makeCoordinator() -> Coordinator {
        Coordinator(view)
    }

    func makeWKInterfaceObject(context: Context) -> WKInterfaceAuthorizationAppleIDButton {
        let style: WKInterfaceAuthorizationAppleIDButton.Style = view.attribute("Style") == "White" ? .white : .default
        return WKInterfaceAuthorizationAppleIDButton(style: style, target: context.coordinator, action: #selector(Coordinator.tap))
    }

    func updateWKInterfaceObject(_ button: WKInterfaceAuthorizationAppleIDButton, context: Context) {
        context.coordinator.view = view
        button.setAccessibilityLabel(view.attribute("Description"))
    }
}
