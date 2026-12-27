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
        app.launchArguments = ["--watchious-click=%2B1", "--watchious-click=%2B1", "--watchious-click=%2B1"]
        app.launch()
        pause(15)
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
        press(0.5, 0.45)
        pause(3)
        for _ in 1...3 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 1)
            pause(1)
        }
        note("end of the gallery", tree: false)
        press(0.5, 0.77)
        pause(3)
        note("the app's widgets", tree: false)
        for turn in 1...4 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
            pause(2)
            note("the app's widgets \(turn)", tree: false)
        }
        press(0.5, 0.6)
        pause(3)
        press(0.12, 0.13)
        pause(4)
        note("the card in the stack")
        press(0.3, 0.68)
        pause(5)
        note("after a tap on the card", tree: false)
        openStack()
        press(0.85, 0.6)
        pause(5)
        note("after a tap on the first button", tree: false)
        openStack()
        press(0.85, 0.77)
        pause(5)
        note("after a tap on the second button", tree: false)
        let minute = app.buttons["1 min"].firstMatch
        if minute.waitForExistence(timeout: 5) { minute.tap() } else { press(0.5, 0.34) }
        pause(3)
        note("the break", tree: false)
        openStack()
        pause(15)
        note("the break's card 15 seconds later", tree: false)
        pause(50)
        note("the card after the break", tree: false)
    }

    // As the first time: to the stack's end, "Edit", and the tick, which leads back to the app's card.
    private func openStack() {
        XCUIDevice.shared.press(.home)
        pause(3)
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(1)
        note("the stack opens", tree: false)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(2)
        note("the stack's end", tree: false)
        press(0.5, 0.82)
        pause(2)
        note("your widgets", tree: false)
        press(0.12, 0.13)
        pause(4)
        note("the stack", tree: false)
    }
}
