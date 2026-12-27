import SwiftUI
import WidgetKit

@main
struct ProbeApp: App {
    @State private var text = "started"
    private let store = UserDefaults(suiteName: "group.com.kebechet.watchious.probe")

    var body: some Scene {
        WindowGroup {
            VStack {
                Text("log").accessibilityLabel("log").accessibilityValue(text)
                Button("Add 100") {
                    store?.set((store?.integer(forKey: "steps") ?? 0) + 100, forKey: "steps")
                    WidgetCenter.shared.reloadAllTimelines()
                    describe("added")
                }
                Text(text).font(.footnote)
            }
            .onAppear { describe("appeared") }
            .onOpenURL { text += " opened \($0)" }
        }
    }

    private func describe(_ what: String) {
        text += " \(what) steps=\(store?.integer(forKey: "steps") ?? -1)"
        WidgetCenter.shared.getCurrentConfigurations { result in
            let found = switch result {
                case .success(let widgets): widgets.map { "\($0.kind)/\($0.family)" }.joined(separator: ",")
                case .failure(let error): "\(error)"
            }
            Task { @MainActor in text += " widgets=[\(found)]" }
        }
    }
}
