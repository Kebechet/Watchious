import AppIntents

// For AppleAppIntents.cs: what the Action button of an Apple Watch Ultra does while a workout of the app runs
// (https://developer.apple.com/documentation/appintents/actionbuttonarticle#Donate-the-next-action).

// The build adds it to WatchiousActionButton in an app that has a workout for the button (ActionButtonFiles.cs).
protocol WatchiousActionButtonSource {
    static func setNextAction(_ id: String) async throws
}

enum WatchiousActionButton {
    // As any type, because the compiler warns of a cast whose answer it knows: it sees the whole app.
    static let type: Any.Type = WatchiousActionButton.self
}

@_cdecl("watchious_action_button_set_next")
public func setNextActionOfActionButton(
    _ id: UnsafePointer<CChar>, _ token: Int64, _ callback: @escaping @convention(c) (Int64, UnsafePointer<CChar>?) -> Void
) {
    let id = String(cString: id)
    Task { @MainActor in
        do {
            if let source = WatchiousActionButton.type as? any WatchiousActionButtonSource.Type {
                try await source.setNextAction(id)
            }
            callback(token, nil)
        } catch {
            error.localizedDescription.withCString { callback(token, $0) }
        }
    }
}
