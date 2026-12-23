import Foundation

// Work that C# does for watchOS, which may suspend the app once the host says that it is done: the response to a
// notification, a background refresh. C# gets a token and gives it back with watchious_work_done.
@MainActor
final class WatchiousPendingWork {
    static let shared = WatchiousPendingWork()

    private var waiting: [Int64: CheckedContinuation<Void, Never>] = [:]
    private var lastToken: Int64 = 0

    // Returns when C# is done.
    func run(_ start: (Int64) -> Void) async {
        lastToken += 1
        let token = lastToken
        await withCheckedContinuation { continuation in
            waiting[token] = continuation
            start(token)
        }
    }

    fileprivate func finish(_ token: Int64) {
        waiting.removeValue(forKey: token)?.resume()
    }
}

@_cdecl("watchious_work_done")
public func watchiousWorkDone(_ token: Int64) {
    Task { @MainActor in
        WatchiousPendingWork.shared.finish(token)
    }
}
