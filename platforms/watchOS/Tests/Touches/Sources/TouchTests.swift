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

    private let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")

    private var log: String {
        let text = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'PROBE'")).firstMatch
        return text.exists ? text.label : "no log on the screen"
    }

    private func tapButton(_ text: String) {
        for _ in 0..<12 where !(app.buttons[text].firstMatch.exists && app.buttons[text].firstMatch.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.2)
        }
        app.buttons[text].firstMatch.tap()
    }

    private func dump(_ name: String) {
        takePicture(name)
        for (owner, tree) in [("app", app.debugDescription), ("system", system.debugDescription)] {
            print("PROBE \(name) \(owner):")
            for line in tree.split(separator: "\n").prefix(90) where line.contains("label:") || line.contains("identifier:") || line.contains("Key") || line.contains("TextField") || line.contains("TextView") {
                print("PROBE   \(line.trimmingCharacters(in: .whitespaces).prefix(190))")
            }
        }
    }

    private func at(_ x: CGFloat, _ y: CGFloat) {
        app.coordinate(withNormalizedOffset: CGVector(dx: x, dy: y)).tap()
    }

    private func bottom() {
        for _ in 0..<4 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        }
    }

    func testAAskAndGoBack() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Ask")
        Thread.sleep(forTimeInterval: 4)
        dump("ask")
        Thread.sleep(forTimeInterval: 4)
        takePicture("ask later")
        at(0.13, 0.1)
        Thread.sleep(forTimeInterval: 3)
        dump("after the corner")
        bottom()
        takePicture("log")
        print("PROBE log ask: \(log)")
    }

    func testBAskAndType() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Ask")
        Thread.sleep(forTimeInterval: 4)
        for owner in [app, system] {
            print("PROBE keys \(owner == app ? "app" : "system"): \(owner.keys.count) keyboards \(owner.keyboards.count) fields \(owner.textFields.count) \(owner.textViews.count)")
        }
        let keyed = app.keys.count > 0 ? app : system
        for letter in ["h", "i"] {
            let key = keyed.keys.matching(NSPredicate(format: "label ==[c] %@", letter)).firstMatch
            if key.exists { key.tap() } else { print("PROBE no key \(letter)") }
        }
        Thread.sleep(forTimeInterval: 1)
        dump("typed")
        for name in ["Done", "done", "Send", "OK"] {
            let button = [app, system].map { $0.buttons[name].firstMatch }.first { $0.exists }
            if let button {
                button.tap()
                break
            }
            print("PROBE no \(name)")
        }
        Thread.sleep(forTimeInterval: 3)
        dump("after typing")
        bottom()
        print("PROBE log typed: \(log)")
    }

    func testCSuggestions() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Suggest")
        Thread.sleep(forTimeInterval: 4)
        dump("suggest")
        let choices = [app, system].flatMap { [$0.buttons["Yes please"].firstMatch, $0.staticTexts["Yes please"].firstMatch] }
        if let choice = choices.first(where: { $0.exists }) {
            choice.tap()
        } else {
            print("PROBE no suggestion")
        }
        Thread.sleep(forTimeInterval: 3)
        dump("after the suggestion")
        bottom()
        print("PROBE log suggest: \(log)")
    }

    func testDStop() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Stop")
        Thread.sleep(forTimeInterval: 2)
        takePicture("before")
        Thread.sleep(forTimeInterval: 7)
        takePicture("after")
        bottom()
        print("PROBE log stop: \(log)")
        tapButton("Ask")
        Thread.sleep(forTimeInterval: 3)
        takePicture("asked again")
    }

    func testETwice() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Twice")
        Thread.sleep(forTimeInterval: 4)
        takePicture("first")
        at(0.13, 0.1)
        Thread.sleep(forTimeInterval: 4)
        takePicture("second")
        at(0.13, 0.1)
        Thread.sleep(forTimeInterval: 3)
        takePicture("both")
        bottom()
        print("PROBE log twice: \(log)")
    }

    func testFRates() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Rates")
        for _ in 0..<120 {
            Thread.sleep(forTimeInterval: 1)
            if log.contains("done") || log.contains("Exception") { break }
        }
        bottom()
        print("PROBE log rates: \(log)")
        takePicture("rates")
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
