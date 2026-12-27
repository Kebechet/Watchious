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
        print("ZZ log \(log)")
        note("app", tree: false)
        XCUIDevice.shared.press(.home)
        pause(3)
        note("home")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(3)
        note("stack")
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(3)
        note("stack end")
        press(0.5, 0.5, 1.5)
        note("long press")
        for label in ["Add", "Add Widget", "add", "plus", "Edit"] {
            let button = system.buttons.matching(NSPredicate(format: "label CONTAINS[c] %@", label)).firstMatch
            if button.exists {
                print("ZZ button \(label): \(button.label) \(button.identifier)")
                button.tap()
                pause(3)
                note("after \(label)")
                break
            }
        }
        let probe = system.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS 'Probe' OR label CONTAINS 'Steps'")).firstMatch
        for _ in 0..<8 where !probe.exists {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.6)
            pause(1)
        }
        note("gallery")
        if probe.exists {
            print("ZZ found \(probe.label)")
            probe.tap()
            pause(3)
            note("chosen")
        }
        XCUIDevice.shared.press(.home)
        pause(3)
        note("home again")
        app.activate()
        pause(3)
        print("ZZ log \(log)")
    }
}
