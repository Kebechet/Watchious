import SwiftUI
import WatchKit

// A dialog that closes by itself (IDialogService.DisplayConfirmationAsync in C#). watchOS has none of its own.
struct ConfirmationView: View {
    let dialog: UiNode
    let close: () -> Void

    @Environment(\.appTheme) private var theme
    @Environment(\.accessibilityReduceMotion) private var reducesMotion
    @State private var isShown = false

    var body: some View {
        VStack(spacing: 8) {
            Image(systemName: look.symbol)
                .font(.system(size: 56, weight: .medium))
                .foregroundStyle(look.color)
                .symbolEffect(.bounce, value: isShown && !reducesMotion)
                .accessibilityHidden(true)
            Text(text)
                .font(.headline)
                .multilineTextAlignment(.center)
                .minimumScaleFactor(0.6)
        }
        .scenePadding(.horizontal)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(.black, ignoresSafeAreaEdges: .all)
        // Keeps VoiceOver, too, off the page behind it.
        .accessibilityAddTraits(.isModal)
        .task {
            isShown = true
            if let haptic = look.haptic {
                WKInterfaceDevice.current().play(haptic)
            }
            AccessibilityNotification.Announcement(text).post()
            try? await Task.sleep(for: duration)
            if !Task.isCancelled {
                close()
            }
        }
    }

    private var text: String {
        dialog.attribute("Title") ?? ""
    }

    private var duration: Duration {
        dialog.attribute("Duration").flatMap(Int.init).map { .milliseconds($0) } ?? .seconds(2)
    }

    private var look: (symbol: String, color: Color, haptic: WKHapticType?) {
        switch dialog.attribute("Kind") {
        case "Failure":
            return ("xmark.circle.fill", theme.color("Error") ?? .red, .failure)
        case "OpenOnPhone":
            return ("iphone", theme.color("Primary") ?? .white, nil)
        case "Success":
            break
        case let kind:
            reportUnknownValue(kind ?? "", of: "Kind", on: dialog.type)
        }
        return ("checkmark.circle.fill", .green, .success)
    }
}
