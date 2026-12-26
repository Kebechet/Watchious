import Foundation
import os

// Marks the moment at which .NET's first screen is on the display, as "Fully drawn" does in Android's log: in Instruments among the points
// of interest, and in `log show --signpost`.
@MainActor
enum AppStart {
    private static let signposter = OSSignposter(subsystem: Bundle.main.bundleIdentifier ?? "Watchious", category: .pointsOfInterest)
    private static var isMarked = false

    static func firstScreenIsReady() {
        guard !isMarked else {
            return
        }
        isMarked = true
        // SwiftUI draws it at the end of this turn of the run loop.
        DispatchQueue.main.async {
            let milliseconds = millisecondsSinceProcessStart()
            signposter.emitEvent("First screen", "\(milliseconds) ms after the start of the process")
        }
    }

    // Also what comes before any code of the app, such as loading it.
    private static func millisecondsSinceProcessStart() -> Int {
        var process = kinfo_proc()
        var size = MemoryLayout<kinfo_proc>.stride
        var name = [CTL_KERN, KERN_PROC, KERN_PROC_PID, getpid()]
        guard sysctl(&name, UInt32(name.count), &process, &size, nil, 0) == 0 else {
            return -1
        }
        let start = process.kp_proc.p_un.__p_starttime
        return Int((Date().timeIntervalSince1970 - Double(start.tv_sec)) * 1000 - Double(start.tv_usec) / 1000)
    }
}
