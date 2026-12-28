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
            for line in tree.split(separator: "\n").prefix(90) where line.contains("label:") || line.contains("identifier:") || line.contains("WebView") || line.contains("Remote") {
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

    // Whoever has it: the app, the watch, or nobody.
    private func tapAnywhere(_ text: String) -> Bool {
        for owner in [app, system] {
            for element in [owner.buttons[text].firstMatch, owner.links[text].firstMatch, owner.staticTexts[text].firstMatch] where element.exists {
                print("PROBE taps \(text) \(element.elementType.rawValue) \(element.frame)")
                element.tap()
                return true
            }
        }
        print("PROBE nobody has \(text)")
        return false
    }

    private func goOn() {
        Thread.sleep(forTimeInterval: 5)
        dump("asked")
        _ = tapAnywhere("Continue")
        Thread.sleep(forTimeInterval: 6)
        dump("went on")
    }

    func testAAccount() {
        continueAfterFailure = true
        open("/account")
        tapButton("Sign in")
        goOn()
        if !tapAnywhere("Sign in here") {
            at(0.4, 0.75)
        }
        Thread.sleep(forTimeInterval: 5)
        dump("after the link")
    }

    func testBClose() {
        continueAfterFailure = true
        open("/account")
        tapButton("Sign in")
        goOn()
        if !tapAnywhere("Close") && !tapAnywhere("Cancel") && !tapAnywhere("Done") {
            at(0.13, 0.1)
        }
        Thread.sleep(forTimeInterval: 4)
        dump("closed")
    }

    func testCNow() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Now")
        goOn()
        bottom()
        print("PROBE log now: \(log)")
        takePicture("log")
    }

    func testDUpper() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Upper")
        goOn()
        bottom()
        print("PROBE log upper: \(log)")
    }

    func testEStop() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Stop")
        Thread.sleep(forTimeInterval: 5)
        takePicture("before")
        Thread.sleep(forTimeInterval: 7)
        takePicture("after")
        bottom()
        print("PROBE log stop: \(log)")
        for _ in 0..<4 {
            XCUIDevice.shared.rotateDigitalCrown(delta: -0.5)
        }
        tapButton("Private")
        goOn()
        bottom()
        print("PROBE log private: \(log)")
    }

    func testFDemo() {
        continueAfterFailure = true
        open("/probe")
        tapButton("Demo")
        goOn()
        Thread.sleep(forTimeInterval: 8)
        takePicture("demo")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        takePicture("demo below")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        takePicture("demo at the end")
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 3)
        app.activate()
        Thread.sleep(forTimeInterval: 3)
        dump("back in the app")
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
