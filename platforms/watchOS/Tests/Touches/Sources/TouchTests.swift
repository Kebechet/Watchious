import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")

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

    func testHealth() {
        continueAfterFailure = true
        app.launchArguments = ["--watchious-route=/health"]
        app.launch()
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 60))
        Thread.sleep(forTimeInterval: 10)
        let names = ["Review", "All Requested Data Below", "Turn On All", "Turn All Categories On", "All", "Next", "Continue", "Done", "Allow", "OK"]
        var last = ""
        for step in 0..<16 {
            takePicture("step \(step)")
            let tree = app.debugDescription
            let attachment = XCTAttachment(string: tree)
            attachment.name = "tree \(step)"
            attachment.lifetime = .keepAlways
            add(attachment)
            if app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Mindful minute'")).firstMatch.exists {
                break
            }
            var isTapped = false
            for name in names where name != last {
                let found = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", name)).firstMatch
                if found.exists && found.isHittable {
                    print("PROBE tap \(name) \(found.elementType.rawValue) \(found.frame)")
                    found.tap()
                    last = name
                    isTapped = true
                    break
                }
            }
            if !isTapped {
                print("PROBE scroll")
                XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
                last = ""
            }
            Thread.sleep(forTimeInterval: 3)
        }
        for text in ["Mindful minute", "Glass of water", "I feel calm"] {
            let button = control(text)
            for _ in 0..<12 where !(button.exists && button.isHittable) {
                XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
                Thread.sleep(forTimeInterval: 0.5)
            }
            if button.exists { button.tap() }
            Thread.sleep(forTimeInterval: 3)
            takePicture(text)
            print("PROBE saved \(text): \(app.staticTexts.allElementsBoundByIndex.map(\.label))")
        }
    }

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
