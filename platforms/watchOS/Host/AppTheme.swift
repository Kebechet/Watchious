import SwiftUI

// The app's theme (ITheme), whose colors the NavigationStack has. A color that isn't set is watchOS's own. A view that reads one here
// follows its changes.
struct AppTheme {
    // SwiftUI's color for a List's rows.
    static let plainSurface = Color(.sRGB, red: 242.0 / 255, green: 242.0 / 255, blue: 247.0 / 255, opacity: 0.14)

    var stack: UiNode?

    var primary: Color? {
        own("Primary")
    }

    var surface: Color? {
        own("Surface")
    }

    var onSurface: Color? {
        own("OnSurface")
    }

    // A color as C# sends it (Color.ToProtocol): #RRGGBBAA, or the name of one of the theme's (ThemeColors).
    func color(_ value: Substring) -> Color? {
        switch value {
        case "Primary":
            primary ?? .white
        case "OnPrimary":
            own("OnPrimary") ?? .black
        case "Surface":
            surface ?? Self.plainSurface
        case "OnSurface":
            onSurface ?? .white
        case "Error":
            own("Error") ?? .red
        case "OnError":
            own("OnError") ?? .white
        default:
            hexColor(value)
        }
    }

    private func own(_ name: String) -> Color? {
        guard let stack, let value = stack.attribute(name) else {
            return nil
        }
        guard let color = hexColor(Substring(value)) else {
            reportUnknownValue(value, of: name, on: stack.type)
            return nil
        }
        return color
    }
}

private func hexColor(_ hex: Substring) -> Color? {
    guard hex.hasPrefix("#"), hex.count == 9, let value = UInt32(hex.dropFirst(), radix: 16) else {
        return nil
    }
    return Color(
        .sRGB,
        red: Double((value >> 24) & 0xFF) / 255,
        green: Double((value >> 16) & 0xFF) / 255,
        blue: Double((value >> 8) & 0xFF) / 255,
        opacity: Double(value & 0xFF) / 255)
}

extension EnvironmentValues {
    @Entry var appTheme = AppTheme()
}
