import StoreKit
import StoreKitTest
import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.xctrunner.watchkitapp")

    // Neither this nor tearDown may be async: a failure would then end the test runner, which doesn't try the test again
    // (https://developer.apple.com/forums/thread/809989).
    nonisolated override func setUp() {
        continueAfterFailure = false
    }

    nonisolated override func tearDown() {
        // XCTest calls it on the main thread.
        nonisolated(unsafe) let test = self
        MainActor.assumeIsolated {
            test.takePicture("end")
            if test.testRun?.hasSucceeded == false {
                let tree = XCTAttachment(string: test.app.debugDescription)
                tree.name = "tree"
                tree.lifetime = .keepAlways
                test.add(tree)
            }
        }
    }

    private let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")

    private func texts(_ name: String) {
        takePicture(name)
        print("PROBE \(name): \(app.staticTexts.allElementsBoundByIndex.map(\.label)) | \(app.buttons.allElementsBoundByIndex.map(\.label))")
        print("PROBE \(name), system: \(system.staticTexts.allElementsBoundByIndex.map(\.label)) | \(system.buttons.allElementsBoundByIndex.map(\.label))")
    }

    private func find(_ text: String, _ delta: CGFloat = 0.3) {
        let element = control(text)
        for _ in 0..<15 where !(element.exists && element.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: delta)
            Thread.sleep(forTimeInterval: 0.5)
        }
        if element.exists { element.tap() } else { print("PROBE no \(text)") }
    }

    private func buy(_ product: String, _ name: String) {
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        find(product)
        Thread.sleep(forTimeInterval: 5)
        texts(name)
        XCUIDevice.shared.rotateDigitalCrown(delta: 5)
        Thread.sleep(forTimeInterval: 1)
        texts("\(name), below")
    }

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    func testP1Store() async throws {
        continueAfterFailure = true
        let file = FileManager.default.temporaryDirectory.appending(path: "Store.storekit")
        try Data(Self.store.utf8).write(to: file)
        let session = try SKTestSession(contentsOf: file)
        session.resetToDefaultState()
        session.clearTransactions()
        session.timeRate = .oneRenewalEveryFiveMinutes
        func owned(_ name: String) {
            print("PROBE \(name), session: \(session.allTransactions().map { "\($0.productIdentifier) \($0.state.rawValue) pending \($0.pendingAskToBuyConfirmation) id \($0.identifier)" })")
        }

        app.launchArguments = ["--watchious-route=/store"]
        app.launch()
        pause(15)
        texts("store")
        guard app.buttons.count > 2 else { return print("PROBE the app doesn't see the test store") }

        // The dialog of the test store: once closed, once accepted.
        find("Plus, a month")
        pause(6)
        texts("dialog")
        for line in app.debugDescription.split(separator: "\n").prefix(80) where line.contains("label:") { print("PROBE dialog tree \(line.prefix(180))") }
        for name in ["Cancel", "Close"] {
            for owner in [app, system] where owner.buttons[name].firstMatch.exists { owner.buttons[name].firstMatch.tap(); print("PROBE tapped \(name)") }
        }
        pause(4)
        texts("cancelled")
        owned("cancelled")

        session.disableDialogs = true
        app.terminate()
        app.launch()
        pause(10)
        buy("Plus, a month", "month")
        owned("month")
        buy("A coffee", "coffee")
        buy("A coffee", "coffee twice")
        owned("coffee twice")
        buy("Plus, a year", "year")
        owned("year")

        session.askToBuyEnabled = true
        buy("A coffee", "coffee to ask for")
        owned("coffee to ask for")
        for transaction in session.allTransactions() where transaction.pendingAskToBuyConfirmation {
            try session.approveAskToBuyTransaction(identifier: transaction.identifier)
        }
        pause(5)
        texts("approved")
        session.askToBuyEnabled = false

        for transaction in session.allTransactions() where transaction.productIdentifier.hasPrefix("plus") {
            do { try session.refundTransaction(identifier: transaction.identifier) } catch { print("PROBE refund of \(transaction.identifier): \(error)") }
        }
        pause(5)
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        texts("refunded")
        owned("refunded")

        try await session.setSimulatedError(.generic(.networkError(URLError(.notConnectedToInternet))), forAPI: .purchase)
        buy("A coffee", "no network")
        try await session.setSimulatedError(.purchase(.purchaseNotAllowed), forAPI: .purchase)
        buy("A coffee", "not allowed")
        try await session.setSimulatedError(nil, forAPI: .purchase)

        buy("Plus, a year", "year again")
        app.terminate()
        app.launch()
        pause(10)
        texts("started again")
        find("Restore purchases")
        pause(6)
        texts("restored")
        try session.expireSubscription(productIdentifier: "plus.yearly")
        pause(5)
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        texts("expired")
        owned("expired")
    }

    private static let store = #"""
{
  "identifier": "6D0A1B2C",
  "nonRenewingSubscriptions": [],
  "products": [
    {
      "displayPrice": "1.99",
      "familyShareable": false,
      "internalID": "6500000001",
      "localizations": [
        {
          "description": "A coffee for the developer",
          "displayName": "A coffee",
          "locale": "en_US"
        }
      ],
      "productID": "coffee",
      "referenceName": "Coffee",
      "type": "Consumable"
    }
  ],
  "settings": {
    "_locale": "en_US",
    "_storefront": "USA"
  },
  "subscriptionGroups": [
    {
      "id": "21500001",
      "localizations": [],
      "name": "Plus",
      "subscriptions": [
        {
          "adHocOffers": [],
          "codeOffers": [],
          "displayPrice": "19.99",
          "familyShareable": false,
          "groupNumber": 1,
          "internalID": "6500000002",
          "introductoryOffer": {
            "internalID": "6500000004",
            "paymentMode": "free",
            "subscriptionPeriod": "P1W"
          },
          "localizations": [
            {
              "description": "Plus, a year",
              "displayName": "Plus, a year",
              "locale": "en_US"
            }
          ],
          "productID": "plus.yearly",
          "recurringSubscriptionPeriod": "P1Y",
          "referenceName": "Yearly",
          "subscriptionGroupID": "21500001",
          "type": "RecurringSubscription"
        },
        {
          "adHocOffers": [],
          "codeOffers": [],
          "displayPrice": "2.99",
          "familyShareable": false,
          "groupNumber": 1,
          "internalID": "6500000003",
          "introductoryOffer": null,
          "localizations": [
            {
              "description": "Plus, a month",
              "displayName": "Plus, a month",
              "locale": "en_US"
            }
          ],
          "productID": "plus.monthly",
          "recurringSubscriptionPeriod": "P1M",
          "referenceName": "Monthly",
          "subscriptionGroupID": "21500001",
          "type": "RecurringSubscription"
        }
      ]
    }
  ],
  "version": {
    "major": 3,
    "minor": 0
  }
}
"""#

    private func open(_ route: String, until text: String? = nil) {
        app.launchArguments = ["--watchious-route=\(route)"]
        app.launch()
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 60))
        XCTAssertTrue((text.map { control($0) } ?? app.staticTexts.firstMatch).waitForExistence(timeout: 30))
        takePicture("open")
    }

    // The control with the text, or whose description begins with it.
    private func control(_ text: String) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", text)).firstMatch
    }

    // The watch gives it to a control or to the page a moment after a page came or a finger left the screen.
    private func waitForTheCrown() {
        Thread.sleep(forTimeInterval: 1)
    }

    // As a part of the screen's width. It starts where the finger has enough room for it.
    private func drag(_ element: XCUIElement, by width: CGFloat) {
        let screen = app.frame
        let x = max(element.frame.midX / screen.width, min(0.95, 0.05 - width))
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: x, dy: element.frame.midY / screen.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: width * screen.width, dy: 0)))
    }

    private func pull(by height: CGFloat) {
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.45))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: height)))
    }

    private func waitUntil(line: UInt = #line, _ isTrue: () -> Bool) {
        let end = Date.now.addingTimeInterval(5)
        while !isTrue() {
            guard Date.now < end else {
                return XCTFail("Not true after 5 seconds.", line: line)
            }
            Thread.sleep(forTimeInterval: 0.2)
        }
    }

    private func waitUntilGone(_ text: String) {
        XCTAssertTrue(control(text).waitForNonExistence(timeout: 5), "\"\(text)\" is still there.")
    }

    // They come along with CI's logs.
    private func takePicture(_ name: String) {
        let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        picture.name = name
        picture.lifetime = .keepAlways
        add(picture)
    }
}
