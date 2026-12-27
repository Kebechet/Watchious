import Foundation
import WidgetKit

// Gives the count to the widget, called by CounterWidget.cs. The widget's process can read only what is in the App Group of both
// (Widgets/Entitlements.plist).
@_cdecl("counter_widget_show")
public func showCounterWidget(_ count: Int32) {
    guard let store = UserDefaults(suiteName: "group.com.kebechet.watchious.counter"), store.integer(forKey: "count") != count else {
        return
    }
    store.set(Int(count), forKey: "count")
    WidgetCenter.shared.reloadTimelines(ofKind: "Counter")
}
