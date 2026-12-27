import XCTest

@MainActor
final class ProbeTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")
    private let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
    private var number = 0

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func note(_ what: String) {
        number += 1
        let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        picture.name = "\(number) \(what)"
        picture.lifetime = .keepAlways
        add(picture)
        print("ZZ \(Date()) \(what)")
    }

    private func press(_ x: CGFloat, _ y: CGFloat) {
        system.coordinate(withNormalizedOffset: CGVector(dx: x, dy: y)).tap()
        pause(2)
    }

    func testFirst() { probe(turns: 0) }
    func testLast() { probe(turns: 4) }

    private func probe(turns: Int) {
        start([], "first start")
        toEdit()
        press(0.5, 0.45)
        pause(3)
        for _ in 1...3 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 1)
            pause(1)
        }
        press(0.5, 0.77)
        pause(3)
        for _ in 0..<turns {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
            pause(2)
        }
        note("the app's widgets")
        press(0.5, 0.55)
        pause(3)
        press(0.12, 0.13)
        pause(4)
        note("added")
        start([], "start without the argument")
        openStack("after the start without")
        start([], "another start without the argument")
        openStack("after another start without")
        start(["--watchious-reload-widgets"], "start with the argument")
        openStack("after the start with it")
    }

    private func start(_ arguments: [String], _ name: String) {
        app.terminate()
        app.launchArguments = arguments
        app.launch()
        pause(15)
        note(name)
    }

    private func toEdit() {
        XCUIDevice.shared.press(.home)
        pause(3)
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(1)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(2)
        press(0.5, 0.82)
        pause(2)
    }

    private func openStack(_ name: String) {
        toEdit()
        press(0.12, 0.13)
        pause(4)
        note(name)
    }
}
