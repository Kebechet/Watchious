import Foundation
import WidgetKit

// For AppleGlanceSurface.cs, which writes what the complications and the cards show into the App Group's folder.

// Null when the app isn't signed for the group. A UTF-8 string from strdup, which C# frees.
@_cdecl("watchious_glance_group_container")
public func findGroupContainer(_ group: UnsafePointer<CChar>) -> UnsafeMutablePointer<CChar>? {
    guard let container = FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: String(cString: group)) else {
        return nil
    }
    return strdup(container.path(percentEncoded: false))
}

@_cdecl("watchious_glance_reload")
public func reloadWidget(_ kind: UnsafePointer<CChar>) {
    WidgetCenter.shared.reloadTimelines(ofKind: String(cString: kind))
}
