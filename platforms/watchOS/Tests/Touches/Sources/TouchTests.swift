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

    private func note(_ name: String) {
        Thread.sleep(forTimeInterval: 2.5)
        takePicture(name)
        print("PROBE \(name): \(app.buttons.allElementsBoundByIndex.map(\.label))")
    }

    private func allowLocation() {
        let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        let allow = system.buttons["Allow While Using App"].firstMatch
        print("PROBE question \(allow.waitForExistence(timeout: 12))")
        if allow.exists {
            for _ in 0..<15 where !allow.isHittable { XCUIDevice.shared.rotateDigitalCrown(delta: 0.3) }
            allow.tap()
        }
        Thread.sleep(forTimeInterval: 6)
    }

    private func drag(_ from: CGVector, _ to: CGVector) {
        app.coordinate(withNormalizedOffset: from).press(forDuration: 0.05, thenDragTo: app.coordinate(withNormalizedOffset: to))
    }

    private func press(_ text: String) {
        let button = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", text)).firstMatch
        if button.waitForExistence(timeout: 5) { button.tap() } else { print("PROBE no \(text)") }
    }

    private func tree(_ name: String) {
        print("PROBE tree \(name)")
        app.debugDescription.split(separator: "\n").prefix(90).forEach { print("TREE \($0)") }
    }

    func testMapOfTheUser() {
        continueAfterFailure = true
        open("/map")
        allowLocation()
        note("opened")
        tree("opened")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        note("crown down")
        XCUIDevice.shared.rotateDigitalCrown(delta: -0.6)
        note("crown up")
        Thread.sleep(forTimeInterval: 8)
        note("still following")
        drag(CGVector(dx: 0.35, dy: 0.5), CGVector(dx: 0.7, dy: 0.45))
        note("dragged")
        Thread.sleep(forTimeInterval: 5)
        note("stays")
        press("Follow me")
        note("following again")
        press("My car is here")
        Thread.sleep(forTimeInterval: 4)
        note("car")
        tree("car")
        let car = app.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS 'Car'")).firstMatch
        print("PROBE car \(car.exists) \(car.exists ? "\(car.frame) \(car.elementType.rawValue)" : "")")
        if car.exists { car.tap() }
        note("car tapped")
        if app.buttons["Keep"].firstMatch.exists { app.buttons["Keep"].firstMatch.tap() }
        note("kept")
        press("State")
        note("pictures")
        Thread.sleep(forTimeInterval: 5)
        note("pictures later")
        drag(CGVector(dx: 0.0, dy: 0.5), CGVector(dx: 0.7, dy: 0.5))
        note("swiped from the edge")
    }

    func testMapOfAWalk() {
        continueAfterFailure = true
        open("/walk")
        for _ in 0..<12 where !(app.buttons["Start"].firstMatch.exists && app.buttons["Start"].firstMatch.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        }
        app.buttons["Start"].firstMatch.tap()
        allowLocation()
        Thread.sleep(forTimeInterval: 25)
        for _ in 0..<12 where !(app.buttons["Map"].firstMatch.exists && app.buttons["Map"].firstMatch.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        }
        app.buttons["Map"].firstMatch.tap()
        Thread.sleep(forTimeInterval: 6)
        note("walk")
        tree("walk")
        Thread.sleep(forTimeInterval: 15)
        note("walk goes on")
        let start = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Start'")).firstMatch
        if start.exists { start.tap() }
        note("start tapped")
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 20)
        app.activate()
        note("after the watch face")
        press("Follow me")
        note("walk followed")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        note("walk zoomed")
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
