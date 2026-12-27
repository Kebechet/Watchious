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
        let bread = control("Bread").frame
        let dairy = control("Dairy").frame

        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("down")
        let breadBelow = control("Bread").frame
        XCUIDevice.shared.rotateDigitalCrown(delta: -1)

        XCTAssertLessThan(breadBelow.minY, bread.minY - 20)
        XCTAssertTrue(control("Dairy").waitForExistence(timeout: 5))
        XCTAssertEqual(control("Dairy").frame.minX, dairy.minX, accuracy: 1)
    }

    func testAControlHearsLongPressesAndSwipes() {
        open("/gestures")

        control("5 km").press(forDuration: 1.2)
        XCTAssertTrue(control("Held the run").waitForExistence(timeout: 5))
        drag(control("5 km"), by: -0.4)
        XCTAssertTrue(control("Swiped Left").waitForExistence(timeout: 5))
    }

    private func open(_ route: String) {
        app.launchArguments = ["--watchious-route=\(route)"]
        app.launch()
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 60))
        XCTAssertTrue(app.staticTexts.firstMatch.waitForExistence(timeout: 30))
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
