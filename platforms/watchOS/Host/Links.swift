import Foundation
import WatchKit

// Opens a phone number, a message or the watch app that a web link belongs to.
@_cdecl("watchious_link_open")
public func watchiousLinkOpen(_ url: UnsafePointer<CChar>) {
    guard let url = URL(string: String(cString: url)) else {
        return
    }
    DispatchQueue.main.async {
        WKApplication.shared().openSystemURL(url)
    }
}

// watchOS has no way to open a page on the iPhone. It can offer it there, as Handoff's current activity.
@_cdecl("watchious_link_offer_on_phone")
public func watchiousLinkOfferOnPhone(_ url: UnsafePointer<CChar>) {
    guard let url = URL(string: String(cString: url)) else {
        return
    }
    Task { @MainActor in
        PhoneOffer.shared.start(url)
    }
}

@MainActor private final class PhoneOffer {
    static let shared = PhoneOffer()

    private var activity: NSUserActivity?

    func start(_ url: URL) {
        activity?.invalidate()
        let activity = NSUserActivity(activityType: NSUserActivityTypeBrowsingWeb)
        activity.webpageURL = url
        activity.isEligibleForHandoff = true
        activity.becomeCurrent()
        self.activity = activity

        // Else the iPhone shows a page that nobody waits for any more as long as the app runs.
        Task {
            try? await Task.sleep(for: .seconds(600))
            if self.activity === activity {
                activity.invalidate()
                self.activity = nil
            }
        }
    }
}
