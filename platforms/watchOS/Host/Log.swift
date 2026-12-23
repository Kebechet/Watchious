import Foundation
import os

private let subsystem = Bundle.main.bundleIdentifier ?? "Watchious"

// The host's own messages. The app's C# logs with the same subsystem (watchious_log_write), so one filter shows both.
let hostLog = Logger(subsystem: subsystem, category: "Watchious")

// Behind Watchious.Hosts.watchOS's log provider (UnifiedLogLoggerProvider.cs). The text is public: the unified log
// otherwise shows <private> in its place. Information maps to the default level, because Console.app and `log stream`
// hide the info and debug levels until asked for them, and the log keeps neither for later.
@_cdecl("watchious_log_write")
public func watchiousLogWrite(_ level: Int32, _ category: UnsafePointer<CChar>, _ text: UnsafePointer<CChar>) {
    let type: OSLogType
    switch level {
    case 0, 1:
        type = .debug
    case 2:
        type = .default
    case 3, 4:
        type = .error
    default:
        type = .fault
    }
    let message = String(cString: text)
    Logger(subsystem: subsystem, category: String(cString: category)).log(level: type, "\(message, privacy: .public)")
}

@_cdecl("watchious_is_debug_build")
public func watchiousIsDebugBuild() -> Int32 {
    #if DEBUG
    return 1
    #else
    return 0
    #endif
}
