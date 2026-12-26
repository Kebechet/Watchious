import SwiftUI

// What is over the pages of a level (UiNode.pageLevels), one at a time as SwiftUI wants it: the next level in a sheet, or on the last one
// the dialog the app opened (IDialogService in C#). C# removes either when it knows that the user has closed it.
struct Presentations: ViewModifier {
    let level: Int
    let store: WatchiousStore

    // What SwiftUI shows, a dialog or the first page of the next level. What was closed stays it until it's gone from the screen.
    @State private var shown: UiNode?
    // The sheet's, also while it closes, when C# has removed them.
    @State private var sheetPages: [UiNode] = []
    @State private var leftId: UInt32?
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
                        .modifier(ErrorModifier(store: store))
                        // A sheet starts again with watchOS' own.
                        .environment(\.layoutDirection, layoutDirection)
                }
            }
            .sheet(isPresented: isPresented(.modal), onDismiss: showNext) {
                PageLevelView(level: level + 1, pages: sheetPages, store: store)
                    .modifier(ErrorModifier(store: store))
                    .environment(\.layoutDirection, layoutDirection)
            }
            .onChange(of: nextLevel.map(\.id), initial: true) {
                if !nextLevel.isEmpty {
                    sheetPages = nextLevel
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
                // Another page in place of the modal one, in the same sheet.
                let isSameSheet = shown?.type == "Page" && open?.type == "Page"
                if closing == nil, shown == nil || isConfirmation || isSameSheet {
                    showNext()
                }
            }
            // A later dialog or page can have the same id: C# numbers its nodes anew when it starts again in this host, as in live mode.
            .onChange(of: isLeftGone) {
                if isLeftGone {
                    leftId = nil
                }
            }
            // C# kept the pages that the user has left already.
            .onChange(of: stack?.attribute("CancelledBackCount")) {
                if nextLevel.first?.id == leftId {
                    leftId = nil
                }
            }
            .task(id: closing) {
                guard let closing else {
                    return
                }
                if closing == .prompt || closing == .modal {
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
        case alert, actionSheet, prompt, confirmation, modal

        init(_ dialog: UiNode) {
            if dialog.type == "Page" {
                self = .modal
                return
            }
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
        store.navigationStack
    }

    private var nextLevel: [UiNode] {
        let levels = stack?.pageLevels ?? []
        return level + 1 < levels.count ? levels[level + 1] : []
    }

    private var isLeftGone: Bool {
        guard let leftId else {
            return false
        }
        return stack?.children.contains { $0.id == leftId } != true
    }

    private var open: UiNode? {
        let dialog = stack?.children.first { $0.type == "Dialog" && $0.id != leftId }
        if let dialog, dialog.id == shown?.id {
            // A modal page that comes now waits for its answer.
            return dialog
        }
        if let page = nextLevel.first {
            return page.id == leftId ? nil : page
        }
        let isLastLevel = stack?.pageLevels.count == level + 1
        return isLastLevel ? dialog : nil
    }

    private func isPresented(_ kind: Kind) -> Binding<Bool> {
        Binding(
            get: {
                guard let shown else {
                    return false
                }
                let isOpen = kind == .modal ? open?.type == "Page" : shown.id == open?.id
                return isOpen && Kind(shown) == kind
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
        if kind == .modal {
            if let page = nextLevel.first {
                leftId = page.id
                store.goBack(toLevel: level, pageCount: stack?.pageLevels[level].count ?? 0)
            }
        } else if dialog.id == open?.id {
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
        leftId = dialog.id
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
                    WholeWords(dialog.attribute("Title") ?? "")
                        .font(.headline)
                    if let message = dialog.attribute("Message") {
                        WholeWords(message)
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
                if store.lastError == nil {
                    ForEach(dialog.dialogButtons.filter { $0.buttonRole == .cancel }) { button in
                        Button(button.attribute("Text") ?? "", systemImage: "xmark") {
                            answer(button)
                        }
                    }
                } else {
                    // The sheet's button would be over the error, and without an item SwiftUI shows its own.
                    Color.clear
                        .frame(width: 1, height: 1)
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
