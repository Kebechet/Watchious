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
        note("the app's widgets")
        for turn in 1...6 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
            pause(2)
            note("the app's widgets \(turn)", tree: false)
        }
        press(0.5, 0.5)
        pause(3)
        note("after a tap on the widget")
        press(0.12, 0.13)
        pause(4)
        note("after the corner")
        for turn in 1...3 {
            XCUIDevice.shared.rotateDigitalCrown(delta: -0.3)
            pause(2)
            note("stack up \(turn)", tree: false)
        }
        press(0.5, 0.5)
        pause(6)
        note("after a tap in the stack", tree: false)
        app.activate()
        pause(4)
        note("the app again", tree: false)
        print("ZZ \(app.debugDescription)")
    }
}
