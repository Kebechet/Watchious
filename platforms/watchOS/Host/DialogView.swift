import SwiftUI

// The dialog the app opened (IDialogService in C#), over the pages of its NavigationStack. C# removes it when it has the answer.
struct OpenDialog: ViewModifier {
    let stack: UiNode
    let store: WatchiousStore

    // What SwiftUI shows, which the closed dialog stays until it's gone from the screen.
    @State private var shown: UiNode?
    @State private var answeredId: UInt32?
    @State private var closingSince: ContinuousClock.Instant?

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
                }
            }
            .onChange(of: open?.id, initial: true) {
                if shown == nil, closingSince == nil {
                    showNext()
                }
            }
            .task(id: closingSince) {
                // In case SwiftUI doesn't tell.
                try? await Task.sleep(for: .seconds(2))
                if closingSince != nil, !Task.isCancelled {
                    showNext()
                }
            }
    }

    private enum Kind {
        case alert, actionSheet, prompt

        init(_ dialog: UiNode) {
            if dialog.children.contains(where: { $0.type == "TextField" }) {
                // SwiftUI leaves a text field out of an alert on watchOS.
                self = .prompt
            } else {
                self = dialog.attribute("Style") == "ActionSheet" ? .actionSheet : .alert
            }
        }
    }

    private var open: UiNode? {
        stack.children.first { $0.type == "Dialog" && $0.id != answeredId }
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
                    close()
                }
            })
    }

    // SwiftUI calls it when the user taps a button, after the button's own action, and once more when an alert or action sheet has
    // left the screen, half a second later. That second call would close a dialog that already took its place.
    private func close() {
        guard let dialog = shown else {
            if let closingSince, ContinuousClock.now - closingSince > .seconds(0.2) {
                showNext()
            }
            return
        }
        if dialog.id == open?.id {
            answer(dialog, dialog, "dismissed")
        }
        shown = nil
        closingSince = .now
    }

    private func showNext() {
        closingSince = nil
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

    private func buttons(of dialog: UiNode) -> some View {
        ForEach(dialog.dialogButtons) { button in
            Button(button.attribute("Text") ?? "", role: button.buttonRole) {
                click(button)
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

    var buttonRole: ButtonRole? {
        switch attribute("Role") {
        case "Destructive":
            .destructive
        case "Cancel":
            .cancel
        default:
            nil
        }
    }
}
