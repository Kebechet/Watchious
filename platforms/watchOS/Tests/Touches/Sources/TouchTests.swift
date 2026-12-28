import AppIntentsTesting
import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private static let appId = "com.kebechet.watchious.counter.watchkitapp"

    private let app = XCUIApplication(bundleIdentifier: appId)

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

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func note(_ name: String, _ owner: XCUIApplication, tree: Bool = false) {
        takePicture(name)
        print("PROBE \(name), app \(app.state.rawValue): \(owner.staticTexts.allElementsBoundByIndex.map(\.label).prefix(20)) | \(owner.buttons.allElementsBoundByIndex.map(\.label).prefix(20))")
        if tree {
            for line in owner.debugDescription.split(separator: "\n").prefix(90) where line.contains("label:") || line.contains("identifier:") || line.contains("Application") {
                print("PROBE   \(line.trimmingCharacters(in: .whitespaces).prefix(200))")
            }
        }
    }

    private func remind() {
        open("/apis")
        let button = app.buttons["Remind in 10 s"].firstMatch
        for _ in 0..<12 where !(button.exists && button.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
            pause(0.7)
        }
        print("PROBE remind \(button.exists)")
        button.tap()
        for _ in 0..<6 {
            pause(1)
            let allow = system.buttons["Allow"].firstMatch
            if allow.exists { print("PROBE allows"); allow.tap(); pause(2) }
        }
        note("asked", app)
    }

    private func watchIt(_ name: String) {
        for second in 0..<24 {
            takePicture("\(name)-\(second)")
            let probe = system.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Probe count'")).firstMatch
            let own = app.state != .notRunning && app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Probe count'")).firstMatch.exists
            if probe.exists || own {
                print("PROBE \(name) shows after \(second): carousel \(probe.exists), app \(own)")
                break
            }
            pause(0.6)
        }
        pause(2)
        note("\(name)-carousel", system, tree: true)
        if app.state != .notRunning { note("\(name)-app", app, tree: true) }
        for owner in [system, app] where owner.state != .notRunning {
            let plus = owner.buttons["Probe plus"].firstMatch
            if plus.exists {
                plus.tap()
                pause(1)
                note("\(name)-tapped", owner)
            }
        }
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        pause(1)
        note("\(name)-below", system, tree: true)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(1)
        note("\(name)-end", system)
    }

    func testN1WithTheAppBehindTheWatchFace() {
        continueAfterFailure = true
        remind()
        XCUIDevice.shared.press(.home)
        watchIt("behind")
        XCUIDevice.shared.press(.home)
        pause(2)
    }

    func testN2WithTheAppClosed() {
        continueAfterFailure = true
        remind()
        XCUIDevice.shared.press(.home)
        pause(1)
        app.terminate()
        watchIt("closed")
        XCUIDevice.shared.press(.home)
        pause(2)
    }

    func testN3WithTheAppOpen() {
        continueAfterFailure = true
        remind()
        watchIt("open")
    }

    private func count() throws -> Int {
        try XCTUnwrap(Int(control("Count: ").label.dropFirst("Count: ".count)))
    }

    private func runIntent(_ id: String, isOn: Bool? = nil) {
        let ran = expectation(description: "\(id) ran")
        Task {
            do {
                let intent = IntentDefinitions(bundleIdentifier: Self.appId).intents[id]
                try await (isOn.map { intent.makeIntent(value: $0) } ?? intent.makeIntent()).run()
            } catch {
                XCTFail("\(id): \(error)")
            }
            ran.fulfill()
        }
        wait(for: [ran], timeout: 40)
    }

    // Until the page shows the text, or any.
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
