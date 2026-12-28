import UIKit

// Also compiled into the widget extension that Kebechet.Watchious.Glance makes, so it needs nothing else of the host.

// AppleSymbol names any SF Symbol and wins over Icon, the shared set, which stands in when this watchOS doesn't have
// that symbol (one of a newer watchOS, say). An Icon value this host doesn't map shows as a missing symbol.
func findSymbol(named appleSymbol: String?, orOf icon: String?) -> String? {
    let own = appleSymbol.flatMap { $0.isEmpty ? nil : $0 }
    let shared = icon.flatMap { $0.isEmpty ? nil : (watchiousSymbols[$0] ?? $0) }
    if let own, UIImage(systemName: own) != nil || shared == nil {
        return own
    }
    return shared
}

// Watchious's shared icons (Watchious.Controls.Icon) as SF Symbols.
let watchiousSymbols: [String: String] = [
    "Heart": "heart.fill",
    "Star": "star.fill",
    "Bell": "bell.fill",
    "Home": "house.fill",
    "Person": "person.fill",
    "Settings": "gearshape.fill",
    "Info": "info.circle.fill",
    "Warning": "exclamationmark.triangle.fill",
    "Search": "magnifyingglass",
    "Lock": "lock.fill",
    "Plus": "plus",
    "Minus": "minus",
    "Checkmark": "checkmark",
    "Close": "xmark",
    "Edit": "pencil",
    "Delete": "trash.fill",
    "Refresh": "arrow.clockwise",
    "Share": "square.and.arrow.up",
    "ChevronLeft": "chevron.left",
    "ChevronRight": "chevron.right",
    "ChevronUp": "chevron.up",
    "ChevronDown": "chevron.down",
    "ChevronBackward": "chevron.backward",
    "ChevronForward": "chevron.forward",
    "Play": "play.fill",
    "Pause": "pause.fill",
    "Stop": "stop.fill",
    "Microphone": "mic.fill",
    "Speaker": "speaker.wave.2.fill",
    "Music": "music.note",
    "Phone": "phone.fill",
    "Message": "message.fill",
    "Location": "mappin.and.ellipse",
    "Calendar": "calendar",
    "Clock": "clock.fill",
    "Timer": "timer",
    "Alarm": "alarm.fill",
    "Run": "figure.run",
    "Walk": "figure.walk",
    "Bike": "figure.outdoor.cycle",
    "Swim": "figure.pool.swim",
    "Dumbbell": "dumbbell.fill",
    "Flame": "flame.fill",
    "Bolt": "bolt.fill",
    "Drop": "drop.fill",
    "Moon": "moon.fill",
    "Sun": "sun.max.fill",
    "Battery": "battery.100",
    "Wifi": "wifi",
    "List": "list.bullet",
]
