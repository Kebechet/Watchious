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

    func testV0() { tryOut(0) }
    func testV1() { tryOut(1) }
    func testV2() { tryOut(2) }
    func testV3() { tryOut(3) }
    func testV4() { tryOut(4) }
    func testV5() { tryOut(5) }
    func testV6() { tryOut(6) }
    func testV7() { tryOut(7) }
    func testV8() { tryOut(8) }
    func testV9() { tryOut(9) }
    func testW10() { tryOut(10) }
    func testW11() { tryOut(11) }
    func testW12() { tryOut(12) }

    private func tryOut(_ variant: Int) {
        app.launchArguments = ["--watchious-route=/loading", "--pull-variant=\(variant)"]
        app.launch()
        XCTAssertTrue(control("Along the river").waitForExistence(timeout: 60))
        print("TOUCHES variant \(variant) pulls at \(Date().timeIntervalSince1970)")
        pull(by: 100, holdingFor: 0.5)
        Thread.sleep(forTimeInterval: 1.5)
        print("TOUCHES variant \(variant) scrolls at \(Date().timeIntervalSince1970)")
        let place = control("Load again").frame.minY
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.8))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: -30)))
        Thread.sleep(forTimeInterval: 1)
        print("TOUCHES variant \(variant) scrolled by \(place - control("Load again").frame.minY)")
        XCUIDevice.shared.rotateDigitalCrown(delta: -1)
        Thread.sleep(forTimeInterval: 1)
        print("TOUCHES variant \(variant) taps at \(Date().timeIntervalSince1970)")
        control("Style: Automatic").tap()
        print("TOUCHES variant \(variant) tapped: \(control("Style: Automatic").waitForNonExistence(timeout: 3))")
    }

    // How far beyond the top.
    func testXDistances() {
        app.launchArguments = ["--watchious-route=/loading"]
        app.launch()
        XCTAssertTrue(control("Along the river").waitForExistence(timeout: 60))
        print("TOUCHES screen \(app.frame)")
        for distance in [40.0, 60, 80, 100, 120] {
            print("TOUCHES distance pull \(distance) at \(Date().timeIntervalSince1970)")
            pull(by: distance, holdingFor: 0.3)
            Thread.sleep(forTimeInterval: 1.5)
        }
        for turn in [-0.1, -0.3, -1, -2, -5, -10] {
            for velocity in [XCUIGestureVelocity.slow, .default, .fast, XCUIGestureVelocity(rawValue: 20)] {
                print("TOUCHES distance crown \(turn) velocity \(velocity.rawValue) at \(Date().timeIntervalSince1970)")
                XCUIDevice.shared.rotateDigitalCrown(delta: turn, velocity: velocity)
                Thread.sleep(forTimeInterval: 1.5)
            }
        }
        for _ in 0..<2 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 3)
            Thread.sleep(forTimeInterval: 1.5)
            print("TOUCHES distance crown from below at \(Date().timeIntervalSince1970)")
            XCUIDevice.shared.rotateDigitalCrown(delta: -10, velocity: XCUIGestureVelocity(rawValue: 20))
            Thread.sleep(forTimeInterval: 2)
        }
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
