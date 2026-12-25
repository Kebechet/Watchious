import SwiftUI

// The dialog the app opened (IDialogService in C#), over the pages of its NavigationStack. C# removes it when it has the answer.
struct OpenDialog: ViewModifier {
    let store: WatchiousStore

    // What SwiftUI shows, which the closed dialog stays until it's gone from the screen.
    @State private var shown: UiNode?
    @State private var answeredId: UInt32?
    @State private var closing: Kind?
    @Environment(\.layoutDirection) private var layoutDirection

    func body(content: Content) -> some View {
        let title = shown?.attribute("Title") ?? ""
        content
            .alert(title, isPresented: isPresented(.alert), presenting: shown) { dialog in
                buttons(of: dialog)
            } message: { dialog in
                message(of: dialog)
            }
            .confirmationDialog(title, isPresented: isPresented(.actionSheet), titleVisibility: .visible, presenting: shown) { dialog in
                buttons(of: dialog)
            } message: { dialog in
                message(of: dialog)
            }
            .sheet(isPresented: isPresented(.prompt), onDismiss: showNext) {
                if let shown {
                    PromptView(dialog: shown, store: store, answer: click)
                        // A sheet starts again with watchOS' own.
                        .environment(\.layoutDirection, layoutDirection)
                }
            }
            .overlay {
                if let shown, isPresented(.confirmation).wrappedValue {
                    ConfirmationView(dialog: shown) {
                        closeConfirmation(shown)
                    }
                    .id(shown.id)
                    .transition(.opacity)
                }
            }
            .animation(.default, value: isPresented(.confirmation).wrappedValue)
            .onChange(of: open?.id, initial: true) {
                // SwiftUI doesn't tell about a confirmation that C# closed, as it isn't SwiftUI's own.
                let isConfirmation = shown.map(Kind.init) == .confirmation
                if closing == nil, shown == nil || isConfirmation {
                    showNext()
                }
            }
            // A later dialog can have the same id: C# numbers its nodes anew when it starts again in this host, as in live mode.
            .onChange(of: isAnsweredGone) {
                if isAnsweredGone {
                    answeredId = nil
                }
            }
            .task(id: closing) {
                guard let closing else {
                    return
                }
                if closing == .prompt {
                    // SwiftUI tells when a sheet is gone, usually.
                    try? await Task.sleep(for: .seconds(2))
                } else {
                    await Self.waitForFadeOut()
                }
                if !Task.isCancelled {
                    showNext()
                }
            }
    }

    // SwiftUI doesn't tell when an alert or action sheet has left the screen. The next one must not come before that: SwiftUI then takes the
    // next one for the closed one, and shows it not at all or for good. It takes about 0.7 seconds, in which the time that the main thread
    // is busy doesn't count, so this waits in steps that need the main thread too.
    private static func waitForFadeOut() async {
        for _ in 0..<20 {
            try? await Task.sleep(for: .milliseconds(50))
        }
    }

    private enum Kind {
        case alert, actionSheet, prompt, confirmation

        init(_ dialog: UiNode) {
            if dialog.children.contains(where: { $0.type == "TextField" }) {
                // SwiftUI leaves a text field out of an alert on watchOS.
                self = .prompt
                return
            }
            switch dialog.attribute("Style") {
            case "ActionSheet":
                self = .actionSheet
            case "Confirmation":
                self = .confirmation
            default:
                self = .alert
            }
        }
    }

    // Not given to this view: SwiftUI may call a closure that it got before .NET drew the screen anew, with the pages of then.
    private var stack: UiNode? {
        store.tree.root.children.first { $0.type == "NavigationStack" }
    }

    private var isAnsweredGone: Bool {
        guard let answeredId else {
            return false
        }
        return stack?.children.contains { $0.id == answeredId } != true
    }

    private var open: UiNode? {
        stack?.children.first { $0.type == "Dialog" && $0.id != answeredId }
    }

    private func isPresented(_ kind: Kind) -> Binding<Bool> {
        Binding(
            get: {
                guard let shown else {
                    return false
                }
                return shown.id == open?.id && Kind(shown) == kind
            },
            set: { isPresented in
                if !isPresented {
                    close(kind)
                }
            })
    }

    // SwiftUI calls it when the user taps a button, after the button's own action, and once more when an alert or action sheet has
    // left the screen. That second call isn't for a dialog that already took its place after all (waitForFadeOut), which still has no
    // answer: only a button closes an alert or action sheet.
    private func close(_ kind: Kind) {
        guard let dialog = shown, Kind(dialog) == kind else {
            return
        }
        if dialog.id == open?.id {
            guard kind == .prompt else {
                return
            }
            answer(dialog, dialog, "dismissed")
        }
        shown = nil
        closing = kind
    }

    private func closeConfirmation(_ dialog: UiNode) {
        if dialog.id == open?.id {
            answer(dialog, dialog, "dismissed")
        }
        showNext()
    }

    private func showNext() {
        closing = nil
        shown = open
    }

    private func click(_ button: UiNode) {
        if let dialog = shown, dialog.id == open?.id {
            answer(dialog, button, "click")
        }
    }

    private func answer(_ dialog: UiNode, _ sender: UiNode, _ eventName: String) {
        answeredId = dialog.id
        if let eventHandlerId = sender.eventHandlerId(eventName) {
            store.dispatch(eventHandlerId, eventName)
        }
    }

    @ViewBuilder
    private func buttons(of dialog: UiNode) -> some View {
        ForEach(dialog.dialogButtons) { button in
            Button(button.attribute("Text") ?? "", role: button.buttonRole) {
                click(button)
            }
        }
        if Kind(dialog) == .actionSheet, !dialog.dialogButtons.contains(where: { $0.buttonRole == .cancel }) {
            // The ✕ that SwiftUI shows in any case.
            Button("", role: .cancel) {
                if dialog.id == open?.id {
                    answer(dialog, dialog, "dismissed")
                }
            }
        }
    }

    @ViewBuilder
    private func message(of dialog: UiNode) -> some View {
        if let message = dialog.attribute("Message") {
            Text(message)
        }
    }
}

// Looks like an alert, with a text field. Its cancel button is the ✕ at the top.
private struct PromptView: View {
    let dialog: UiNode
    let store: WatchiousStore
    let answer: (UiNode) -> Void

    var body: some View {
        ScrollView {
            VStack(spacing: 8) {
                VStack(spacing: 0) {
                    Text(dialog.attribute("Title") ?? "")
                        .font(.headline)
                    if let message = dialog.attribute("Message") {
                        Text(message)
                    }
                }
                .multilineTextAlignment(.center)
                ForEach(dialog.children.filter { $0.type == "TextField" }) { field in
                    TextFieldNode(node: field, store: store)
                }
                ForEach(dialog.dialogButtons.filter { $0.buttonRole != .cancel }) { button in
                    Button(button.attribute("Text") ?? "", role: button.buttonRole) {
                        answer(button)
                    }
                }
            }
            .scenePadding(.horizontal)
        }
        .toolbar {
            ToolbarItem(placement: .cancellationAction) {
                ForEach(dialog.dialogButtons.filter { $0.buttonRole == .cancel }) { button in
                    Button(button.attribute("Text") ?? "", systemImage: "xmark") {
                        answer(button)
                    }
                }
            }
        }
    }
}

private extension UiNode {
    var dialogButtons: [UiNode] {
        children.filter { $0.type == "Button" }
    }
}
