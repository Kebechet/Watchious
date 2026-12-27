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

    private func answerHealth(until text: String) {
        let names = ["Review", "Turn On All", "Turn All Categories On", "All Requested Data Below", "Next", "Continue", "Done", "Allow", "OK"]
        var last = ""
        for step in 0..<20 {
            Thread.sleep(forTimeInterval: 3)
            texts("question \(step)")
            if control(text).exists { return }
            let tree = XCTAttachment(string: app.debugDescription)
            tree.name = "tree \(step)"
            tree.lifetime = .keepAlways
            add(tree)
            var isTapped = false
            for name in names where name != last {
                let found = control(name)
                if found.exists && found.isHittable {
                    print("PROBE tap \(name) \(found.elementType.rawValue) \(found.frame)")
                    found.tap()
                    last = name
                    isTapped = true
                    break
                }
            }
            if !isTapped {
                XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
                last = ""
            }
        }
    }

    private func find(_ text: String, _ delta: CGFloat = 0.3) {
        let element = control(text)
        for _ in 0..<15 where !(element.exists && element.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: delta)
            Thread.sleep(forTimeInterval: 0.5)
        }
        if element.exists { element.tap() } else { print("PROBE no \(text)") }
    }

    func testTriathlon() {
        continueAfterFailure = true
        open("/triathlon", until: "Start")
        control("Start").tap()
        answerHealth(until: "End")
        Thread.sleep(forTimeInterval: 12)
        texts("swim")
        for sport in ["transition", "bike", "transition 2", "run"] {
            find("Next", -0.3)
            Thread.sleep(forTimeInterval: 12)
            texts(sport)
        }
        XCUIDevice.shared.rotateDigitalCrown(delta: 1)
        Thread.sleep(forTimeInterval: 1)
        texts("run, below")
        XCUIDevice.shared.rotateDigitalCrown(delta: -3)
        find("End", -0.3)
        Thread.sleep(forTimeInterval: 5)
        texts("ended")
        for _ in 0..<4 { XCUIDevice.shared.rotateDigitalCrown(delta: 1) }
        texts("ended, below")
        find("Save")
        answerHealth(until: "Effort")
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        texts("saved")
        XCUIDevice.shared.rotateDigitalCrown(delta: 5)
        find("Save")
        Thread.sleep(forTimeInterval: 4)
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        texts("saved twice")
        find("Probe", 0.3)
        Thread.sleep(forTimeInterval: 25)
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        texts("probe")
        app.terminate()
        app.launchArguments = ["--watchious-route=/workout"]
        app.launch()
        Thread.sleep(forTimeInterval: 6)
        texts("workout")
        find("Start")
        Thread.sleep(forTimeInterval: 10)
        texts("run started")
        find("Lap")
        Thread.sleep(forTimeInterval: 8)
        texts("lap 1")
        find("Pause")
        Thread.sleep(forTimeInterval: 3)
        find("Lap")
        Thread.sleep(forTimeInterval: 3)
        texts("lap 2 while paused")
        find("Resume")
        Thread.sleep(forTimeInterval: 5)
        find("End")
        Thread.sleep(forTimeInterval: 5)
        texts("run ended")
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
