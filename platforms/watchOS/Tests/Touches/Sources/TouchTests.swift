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

        drag(control("Bread"), by: -0.4)
        takePicture("swiped")
        app.buttons["Delete"].firstMatch.tap()

        waitUntilGone("Bread")
        XCTAssertTrue(control("Milk").exists)
    }

    // On Wear OS it deletes the row.
    func testASwipeAcrossARowOnlyShowsItsActions() {
        open("/shopping")

        drag(control("Bread"), by: -0.9)

        XCTAssertTrue(app.buttons["Delete"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertFalse(control("Bread").waitForNonExistence(timeout: 2))
    }

    func testARowOfButtonsScrollsToTheSide() {
        open("/shopping")

        drag(control("Dairy"), by: -0.8)
        takePicture("scrolled")
        control("Frozen").tap()

        waitUntilGone("Milk")
    }

    func testTheCrownScrollsThePageAroundARowOfButtons() {
        open("/shopping")
        let place = control("Dairy").frame.minX

        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)

        takePicture("down")
        XCTAssertLessThan(control("Bread").frame.minY, 130)
        XCUIDevice.shared.rotateDigitalCrown(delta: -1)
        XCTAssertTrue(control("Dairy").waitForExistence(timeout: 5))
        XCTAssertEqual(control("Dairy").frame.minX, place, accuracy: 1)
    }

    func testAControlHearsLongPressesAndSwipes() {
        open("/gestures")

        control("5 km").press(forDuration: 1.2)
        XCTAssertTrue(control("Held the run").waitForExistence(timeout: 5))
        drag(control("5 km"), by: -0.4)
        XCTAssertTrue(control("Swiped Left").waitForExistence(timeout: 5))
    }

    // PULL
    func testAPullAtTheTopLoadsAgain() {
        open("/loading", until: "Along the river")

        pull(by: 100, holdingFor: 0.8)
        takePicture("loading")

        XCTAssertTrue(control("Evening run").waitForExistence(timeout: 10))
        XCTAssertLessThan(control("Evening run").frame.minY, control("Along the river").frame.minY)
        takePicture("loaded")

        pull(by: 100, holdingFor: 0)
        takePicture("again")
        Thread.sleep(forTimeInterval: 4)
        print("TOUCHES rows after two pulls: \(app.staticTexts.matching(NSPredicate(format: "label == %@", "Evening run")).count)")
    }

    func testAShortPullAndTheCrownLoadNothing() {
        open("/loading", until: "Along the river")

        pull(by: 40, holdingFor: 0.3)
        takePicture("short")
        XCUIDevice.shared.rotateDigitalCrown(delta: -1)
        XCUIDevice.shared.rotateDigitalCrown(delta: -3)
        takePicture("crown")

        XCTAssertFalse(control("Evening run").waitForExistence(timeout: 4))
    }

    func testAFlingToTheTop() {
        open("/loading", until: "Along the river")

        for _ in 0..<2 {
            app.swipeUp(velocity: .fast)
        }
        takePicture("down")
        for _ in 0..<3 {
            app.swipeDown(velocity: .fast)
        }
        takePicture("up")

        print("TOUCHES loaded by a fling: \(control("Evening run").waitForExistence(timeout: 4))")
    }

    func testAPullableListCanBeTappedAndScrolled() {
        open("/loading", until: "Along the river")

        control("Style: Automatic").tap()
        XCTAssertTrue(control("Style: Plain").waitForExistence(timeout: 5) || control("Style: Elliptical").waitForExistence(timeout: 1))
        let place = control("Load again").frame.minY
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.8))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: -60)))
        takePicture("scrolled")
        XCTAssertLessThan(control("Load again").frame.minY, place)
    }

    private func pull(by distance: CGFloat, holdingFor seconds: TimeInterval) {
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.45))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: distance)), withVelocity: .default, thenHoldForDuration: seconds)
    }
    // PULL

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

    // As a part of the screen's width. It starts where the finger has enough room for it.
    private func drag(_ element: XCUIElement, by width: CGFloat) {
        let screen = app.frame
        let x = max(element.frame.midX / screen.width, min(0.95, 0.05 - width))
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: x, dy: element.frame.midY / screen.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: width * screen.width, dy: 0)))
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
