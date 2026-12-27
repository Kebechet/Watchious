import CoreText
import SwiftUI

// The app's own fonts (ConfigureFonts), whose files are in the app's bundle.
@MainActor
enum AppFonts {
    // The names that SwiftUI finds the fonts by, which only the files themselves tell. Nil for a file that can't be read.
    private static var names: [String: String?] = [:]

    static func name(ofFile file: String) -> String? {
        if let name = names[file] {
            return name
        }
        let name = register(file)
        names.updateValue(name, forKey: file)
        if name == nil {
            hostLog.error(
                "The app has no font \(file, privacy: .public) that watchOS can read. The fonts of ConfigureFonts are in the project's Resources/Fonts.")
        }
        return name
    }

    // Once a text needs it, instead of UIAppFonts in the Info.plist, with which watchOS loads each of them as the app starts.
    private static func register(_ file: String) -> String? {
        guard
            let url = Bundle.main.url(forResource: file, withExtension: nil),
            let descriptors = CTFontManagerCreateFontDescriptorsFromURL(url as CFURL) as? [CTFontDescriptor],
            let descriptor = descriptors.first
        else {
            return nil
        }
        CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
        return CTFontDescriptorCopyAttribute(descriptor, kCTFontNameAttribute) as? String
    }
}

extension AppTheme {
    // Of a node's FontFamily. The NavigationStack has the app's fonts: "Inter=Inter-Regular.ttf", a line for each name.
    @MainActor
    func fontName(of node: UiNode) -> String? {
        guard let family = node.attribute("FontFamily") else {
            return nil
        }
        for font in (stack?.attribute("Fonts") ?? "").split(separator: "\n") where font.hasPrefix(family + "=") {
            return AppFonts.name(ofFile: String(font.dropFirst(family.count + 1)))
        }
        reportUnknownValue(family, of: "FontFamily", on: node.type)
        return nil
    }
}
