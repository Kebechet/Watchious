import Foundation

// The app's own name, version and folders (IAppInfo, IFileSystem).

// 0 name, 1 bundle identifier, 2 version, 3 build; 10 Library (app data), 11 Library/Caches; 20 the user's languages, the
// most preferred one first. A UTF-8 string from strdup, which C# frees.
@_cdecl("watchious_app_string")
public func watchiousAppString(_ field: Int32) -> UnsafeMutablePointer<CChar>? {
    let info = Bundle.main.infoDictionary ?? [:]
    let value: String
    switch field {
    case 0:
        value = (info["CFBundleDisplayName"] as? String) ?? (info["CFBundleName"] as? String) ?? ""
    case 1:
        value = Bundle.main.bundleIdentifier ?? ""
    case 2:
        value = (info["CFBundleShortVersionString"] as? String) ?? ""
    case 3:
        value = (info["CFBundleVersion"] as? String) ?? ""
    case 10:
        value = FileManager.default.urls(for: .libraryDirectory, in: .userDomainMask).first?.path ?? ""
    case 11:
        value = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first?.path ?? ""
    case 12:
        value = Bundle.main.bundlePath
    case 20:
        value = Locale.preferredLanguages.joined(separator: ",")
    default:
        value = ""
    }
    return strdup(value)
}
