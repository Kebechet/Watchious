import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")

    override func setUp() async throws {
        continueAfterFailure = false
    }

    override func tearDown() async throws {
        takePicture("end")
    }

    func testAShortSwipeShowsTheActionsOfARow() {
        open("/shopping")

        let row = control("Bread")
        drag(row, by: -0.4)
        takePicture("swiped")
        app.buttons["Delete"].firstMatch.tap()

        waitUntilGone("Bread")
        XCTAssertTrue(control("Milk").exists)
    }

    func testASwipeAcrossARowDeletesIt() {
        open("/shopping")

        drag(control("Bread"), by: -0.9)

        waitUntilGone("Bread")
    }

    func testARowOfButtonsScrollsToTheSide() {
        open("/shopping")

        drag(control("Dairy"), by: -0.8)
        takePicture("scrolled")
        drag(control("Milk"), by: 0, down: 0)
        let frozen = control("Frozen")
        if !frozen.isHittable {
            drag(control("Fruit"), by: -0.6)
        }
        frozen.tap()

        waitUntilGone("Milk")
    }

    func testTheCrownOnAPageWithARowOfButtons() {
        open("/shopping")
        let list = control("Milk").frame
        let row = control("Dairy").frame

        XCUIDevice.shared.rotateDigitalCrown(delta: -0.5)

        takePicture("turned")
        print("TOUCHES Milk \(list) -> \(control("Milk").frame), Dairy \(row) -> \(control("Dairy").frame)")
    }

    func testGestures() {
        open("/gestures")

        control("5 km").press(forDuration: 1.2)
        XCTAssertTrue(control("Held the run").waitForExistence(timeout: 5))
        drag(control("5 km"), by: -0.4)
        XCTAssertTrue(control("Swiped Left").waitForExistence(timeout: 5))
    }

    func testPull() {
        open("/shopping")
        let list = control("Milk").frame

        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: 90)), withVelocity: .slow, thenHoldForDuration: 0.5)

        print("TOUCHES pulled \(list) -> \(control("Milk").frame)")
    }

    private func open(_ route: String) {
        app.launchArguments = ["--watchious-route=\(route)"]
        app.launch()
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 60))
        _ = app.staticTexts.firstMatch.waitForExistence(timeout: 30)
        takePicture("open")
        print("TOUCHES \(route)\n\(app.debugDescription)")
    }

    // The control with the text, or whose description begins with it.
    private func control(_ text: String) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", text)).firstMatch
    }

    private func drag(_ element: XCUIElement, by width: CGFloat, down height: CGFloat = 0) {
        let screen = app.frame
        let x = element.frame.midX / screen.width
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: width < 0 ? max(x, 0.95 * min(1, -width + 0.05)) : x, dy: element.frame.midY / screen.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: width * screen.width, dy: height * screen.height)))
    }

    private func waitUntilGone(_ text: String) {
        XCTAssertTrue(control(text).waitForNonExistence(timeout: 5), "\"\(text)\" is still there.")
    }

    private func takePicture(_ name: String) {
        let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        picture.name = "\(name)"
        picture.lifetime = .keepAlways
        add(picture)
    }
}
