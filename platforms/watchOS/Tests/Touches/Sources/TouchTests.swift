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

    private func texts(_ name: String) {
        takePicture(name)
        print("PROBE \(name): \(app.staticTexts.allElementsBoundByIndex.map(\.label)) | \(app.buttons.allElementsBoundByIndex.map(\.label))")
    }

    private func find(_ text: String) {
        let element = control(text)
        for _ in 0..<15 where !(element.exists && element.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
            Thread.sleep(forTimeInterval: 0.5)
        }
        if element.exists { element.tap() } else { print("PROBE no \(text)") }
    }

    func testAnswers() {
        continueAfterFailure = true
        open("/places")
        find("Probe")
        let done = control("probe done")
        print("PROBE done \(done.waitForExistence(timeout: 150))")
        for line in app.staticTexts.allElementsBoundByIndex.map(\.label) where line.hasPrefix("probe") { print("PROBE \(line)") }
    }

    private func openMaps(_ button: String) {
        continueAfterFailure = true
        open("/places")
        find("Find")
        if control("Find my address").exists && !control("On the map").waitForExistence(timeout: 5) {
            app.buttons["Find"].firstMatch.tap()
        }
        print("PROBE place found \(control("On the map").waitForExistence(timeout: 40))")
        texts("found")
        find(button)
        for second in [2, 6, 12] {
            Thread.sleep(forTimeInterval: second == 2 ? 2 : 5)
            takePicture("\(button) after \(second)")
            print("PROBE \(button) after \(second): app state \(app.state.rawValue), maps \(XCUIApplication(bundleIdentifier: "com.apple.NanoMaps").state.rawValue)")
        }
        let maps = XCUIApplication(bundleIdentifier: "com.apple.NanoMaps")
        if maps.state == .runningForeground {
            print("PROBE maps \(maps.staticTexts.allElementsBoundByIndex.map(\.label)) | \(maps.buttons.allElementsBoundByIndex.map(\.label))")
        }
        app.activate()
        Thread.sleep(forTimeInterval: 2)
        texts("back")
    }

    func testMap() { openMaps("On the map") }

    func testWalk() { openMaps("Walk there") }

    func testMyAddress() {
        continueAfterFailure = true
        open("/places")
        find("Find my address")
        Thread.sleep(forTimeInterval: 4)
        let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        takePicture("question")
        print("PROBE question \(system.buttons.allElementsBoundByIndex.map(\.label))")
        for name in ["Allow While Using App", "Allow Once"] where system.buttons[name].firstMatch.exists {
            system.buttons[name].firstMatch.tap()
            break
        }
        Thread.sleep(forTimeInterval: 25)
        texts("my address")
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
