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

    private var log: String {
        app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'PROBE'")).firstMatch.label
    }

    private func tapButton(_ text: String) {
        for _ in 0..<12 where !(app.buttons[text].firstMatch.exists && app.buttons[text].firstMatch.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.2)
        }
        app.buttons[text].firstMatch.tap()
    }

    private func answer() {
        let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        for _ in 0..<10 where system.alerts.count == 0 && !system.buttons["Allow"].exists && !system.buttons["OK"].exists {
            Thread.sleep(forTimeInterval: 1)
        }
        print("PROBE question \(system.staticTexts.allElementsBoundByIndex.map(\.label)) \(system.buttons.allElementsBoundByIndex.map(\.label))")
        takePicture("question")
        for name in ["Allow", "OK"] where system.buttons[name].firstMatch.exists {
            let button = system.buttons[name].firstMatch
            for _ in 0..<15 where !button.isHittable { XCUIDevice.shared.rotateDigitalCrown(delta: 0.3) }
            button.tap()
            return
        }
    }

    private func waitForDone(_ name: String, _ seconds: Double) {
        for _ in 0..<Int(seconds) {
            Thread.sleep(forTimeInterval: 1)
            for _ in 0..<1 where !app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'PROBE'")).firstMatch.exists {
                XCUIDevice.shared.rotateDigitalCrown(delta: 1)
            }
            let text = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'PROBE'")).firstMatch
            if text.exists, text.label.contains("done") || text.label.contains("Exception") { break }
        }
        print("PROBE \(name): \(log)")
        takePicture(name)
    }

    func testASounds() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Sounds")
        waitForDone("sounds", 40)
    }

    func testBMemo() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Memo")
        answer()
        waitForDone("memo", 40)
    }

    private func behind(_ button: String) {
        continueAfterFailure = true
        open("/probe")
        tapButton(button)
        waitForDone(button, 10)
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 5)
        print("PROBE state away \(app.state.rawValue)")
        takePicture("\(button) face")
        Thread.sleep(forTimeInterval: 25)
        print("PROBE state later \(app.state.rawValue)")
        app.activate()
        Thread.sleep(forTimeInterval: 2)
        print("PROBE \(button) back: \(log)")
        if button != "Later" {
            for _ in 0..<3 { XCUIDevice.shared.rotateDigitalCrown(delta: -1) }
            tapButton("End")
            Thread.sleep(forTimeInterval: 5)
            for _ in 0..<3 { XCUIDevice.shared.rotateDigitalCrown(delta: 1) }
        }
        print("PROBE \(button) end: \(log)")
        takePicture("\(button) end")
    }

    func testCBehind() { behind("Behind") }

    func testDPlain() { behind("Plain") }

    func testELater() { behind("Later") }

    func testFMemoPage() {
        continueAfterFailure = true
        open("/memo")
        takePicture("memo page")
        tapButton("Record")
        Thread.sleep(forTimeInterval: 4)
        takePicture("memo records")
        tapButton("Stop")
        Thread.sleep(forTimeInterval: 2)
        takePicture("memo recorded")
        print("PROBE memo page \(app.staticTexts.allElementsBoundByIndex.map(\.label)) \(app.buttons.allElementsBoundByIndex.map(\.label))")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        let play = app.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Play'")).firstMatch
        print("PROBE play \(play.exists)")
        if play.exists { play.tap(); Thread.sleep(forTimeInterval: 1); takePicture("memo plays"); Thread.sleep(forTimeInterval: 6); takePicture("memo ended") }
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
