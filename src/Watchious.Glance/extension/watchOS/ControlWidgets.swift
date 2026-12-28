import AppIntents
import SwiftUI
import WidgetKit

// The build writes a ControlWidget for each WatchiousControlWidget of the app, which is one of these, and what it does as an AppIntent
// (WatchOSControlFiles.cs in Watchious.Doctor). The watch runs the intent in the app, which has it too.

@MainActor
func makeControlButton(
    kind: String, title: LocalizedStringResource, description: LocalizedStringResource, symbol: String, action: some AppIntent
) -> some ControlWidgetConfiguration {
    StaticControlConfiguration(kind: kind) {
        ControlWidgetButton(action: action) {
            Label { Text(title) } icon: { Image(systemName: symbol) }
        }
    }
    .displayName(title)
    .description(description)
}

@MainActor
func makeControlToggle<Action: SetValueIntent>(
    kind: String, title: LocalizedStringResource, description: LocalizedStringResource, symbol: String, offSymbol: String, action: Action
) -> some ControlWidgetConfiguration where Action.ValueType == Bool {
    StaticControlConfiguration(kind: kind, provider: ControlToggleProvider(kind: kind)) { isOn in
        ControlWidgetToggle(isOn: isOn, action: action) {
            Label { Text(title) } icon: { Image(systemName: isOn ? symbol : offSymbol) }
        }
    }
    .displayName(title)
    .description(description)
}

// What the app's IControlToggle said last (ControlToggleData.cs). The watch asks after each tap, and when the app asks it to.
struct ControlToggleProvider: ControlValueProvider {
    let kind: String

    var previewValue: Bool { false }

    func currentValue() async throws -> Bool {
        guard let file = findGlanceFile(kind) else {
            return false
        }
        return (try? JSONDecoder().decode(ControlToggleData.self, from: Data(contentsOf: file)))?.isOn ?? false
    }
}

struct ControlToggleData: Decodable {
    let isOn: Bool
}
