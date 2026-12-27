import XCTest

@MainActor
final class ProbeTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")
    private let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
    private var number = 0

    override func setUp() async throws { continueAfterFailure = true }

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func note(_ what: String, tree: Bool = true) {
        number += 1
        let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        picture.name = "\(number) \(what)"
        picture.lifetime = .keepAlways
        add(picture)
        if tree {
            let text = XCTAttachment(string: system.debugDescription)
            text.name = "\(number) \(what) tree"
            text.lifetime = .keepAlways
            add(text)
        }
    }

    private var log: String { app.descendants(matching: .any)["log"].firstMatch.value as? String ?? "?" }

    private func press(_ x: CGFloat, _ y: CGFloat, _ seconds: Double = 0) {
        let place = system.coordinate(withNormalizedOffset: CGVector(dx: x, dy: y))
        if seconds > 0 { place.press(forDuration: seconds) } else { place.tap() }
        pause(2)
    }

    func test01() {
        app.launch()
        _ = app.descendants(matching: .any)["log"].firstMatch.waitForExistence(timeout: 30)
        pause(2)
        app.buttons["Add 100"].firstMatch.tap()
        pause(2)
        note("app", tree: false)
        XCUIDevice.shared.press(.home)
        pause(3)
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(1)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(2)
        note("stack", tree: false)
        press(0.5, 0.82)
        pause(2)
        note("edit", tree: false)
        press(0.5, 0.45)
        pause(3)
        note("gallery")
        for turn in 1...4 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 1)
            pause(1)
            note("turned \(turn)", tree: false)
        }
        for turn in 1...3 {
            let from = system.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.45))
            from.press(forDuration: 0.05, thenDragTo: from.withOffset(CGVector(dx: 0, dy: 60)), withVelocity: .slow, thenHoldForDuration: 0.5)
            pause(1)
            note("dragged \(turn)", tree: false)
        }
        app.activate()
        pause(3)
        print("ZZ log \(log)")
    }
}
