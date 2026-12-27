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

    func testX1FullSwipeSlowlyAndHold() {
        open("/shopping")
        let row = control("Milk")
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.97, dy: row.frame.midY / app.frame.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: -0.96 * app.frame.width, dy: 0)), withVelocity: .slow, thenHoldForDuration: 0.5)
        print("TOUCHES slow full swipe: gone \(control("Milk").waitForNonExistence(timeout: 4))")
    }

    func testX2FullSwipeFast() {
        open("/shopping")
        let row = control("Milk")
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.97, dy: row.frame.midY / app.frame.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: -0.96 * app.frame.width, dy: 0)), withVelocity: .fast, thenHoldForDuration: 0)
        print("TOUCHES fast full swipe: gone \(control("Milk").waitForNonExistence(timeout: 4))")
    }

    func testX3TwoSwipes() {
        open("/shopping")
        drag(control("Milk"), by: -0.4)
        takePicture("first")
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.6, dy: 0.7))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: -0.55 * app.frame.width, dy: 0)), withVelocity: .slow, thenHoldForDuration: 0.5)
        print("TOUCHES second swipe: gone \(control("Milk").waitForNonExistence(timeout: 4))")
    }

    func testX4Crown() {
        for route in ["/shopping", "/history", "/device", "/", "/chat"] {
            open(route)
            func texts() -> String {
                app.staticTexts.allElementsBoundByIndex.prefix(8).map { "\($0.label) \(Int($0.frame.minY))" }.joined(separator: ", ")
            }
            print("TOUCHES crown \(route) before: \(texts())")
            for delta in [-0.5, -1.0, 1.0, 0.5] {
                XCUIDevice.shared.rotateDigitalCrown(delta: delta)
                Thread.sleep(forTimeInterval: 0.7)
                print("TOUCHES crown \(route) \(delta): \(texts())")
            }
            takePicture("crown")
        }
    }

    func testX5Pull() {
        for route in ["/history", "/loading"] {
            open(route)
            for velocity in [XCUIGestureVelocity.slow, .default, .fast] {
                let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.45))
                start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: 100)), withVelocity: velocity, thenHoldForDuration: 0.5)
                takePicture("pulled")
                Thread.sleep(forTimeInterval: 3)
            }
        }
    }

    private func open(_ route: String) {
        app.launchArguments = ["--watchious-route=\(route)"]
        app.launch()
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 60))
        _ = app.staticTexts.firstMatch.waitForExistence(timeout: 30)
        takePicture("open")
        print("TOUCHES open \(route)")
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
