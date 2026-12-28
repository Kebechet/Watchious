import AppIntentsTesting
import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private static let appId = "com.kebechet.watchious.counter.watchkitapp"

    private let app = XCUIApplication(bundleIdentifier: appId)

    // Neither this nor tearDown may be async: a failure would then end the test runner, which doesn't try the test again
    // (https://developer.apple.com/forums/thread/809989).
    nonisolated override func setUp() {
        continueAfterFailure = false
    }

    nonisolated override func tearDown() {
        // XCTest calls it on the main thread.
        nonisolated(unsafe) let test = self
        MainActor.assumeIsolated {
            test.takePicture("end")
            if test.testRun?.hasSucceeded == false {
                let tree = XCTAttachment(string: test.app.debugDescription)
                tree.name = "tree"
                tree.lifetime = .keepAlways
                test.add(tree)
            }
        }
    }

    private let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func note(_ name: String, _ element: XCUIApplication? = nil, tree: Bool = false) {
        takePicture(name)
        let element = element ?? system
        print("PROBE \(name), app \(app.state.rawValue): \(element.staticTexts.allElementsBoundByIndex.map(\.label).prefix(20)) | \(element.buttons.allElementsBoundByIndex.map(\.label).prefix(20)) | cells \(element.cells.allElementsBoundByIndex.map(\.label).prefix(20)) | switches \(element.switches.allElementsBoundByIndex.map(\.label))")
        if tree {
            for line in element.debugDescription.split(separator: "\n").prefix(150) where line.contains("label:") || line.contains("identifier:") {
                print("PROBE   \(line.trimmingCharacters(in: .whitespaces).prefix(200))")
            }
        }
    }

    private func tap(_ x: Double, _ y: Double) {
        system.coordinate(withNormalizedOffset: CGVector(dx: x, dy: y)).tap()
        pause(2)
    }

    // The side button: a raw event, as the test framework has none for it.
    private func sendButton(page: UInt32, usage: UInt32) -> String {
        guard let type = NSClassFromString("XCDeviceEvent") else { return "no XCDeviceEvent" }
        let make = NSSelectorFromString("deviceEventWithPage:usage:duration:")
        let perform = NSSelectorFromString("performDeviceEvent:error:")
        guard let made = class_getClassMethod(type, make) else { return "no \(make)" }
        guard let performed = class_getInstanceMethod(XCUIDevice.self, perform) else { return "no \(perform)" }
        typealias Make = @convention(c) (AnyClass, Selector, UInt32, UInt32, Double) -> AnyObject
        typealias Perform = @convention(c) (AnyObject, Selector, AnyObject, UnsafeMutableRawPointer?) -> Bool
        let event = unsafeBitCast(method_getImplementation(made), to: Make.self)(type, make, page, usage, 0.1)
        return "\(unsafeBitCast(method_getImplementation(performed), to: Perform.self)(XCUIDevice.shared, perform, event, nil))"
    }

    func testP1SideButton() {
        continueAfterFailure = true
        open("/settings", until: "Units")
        var count: UInt32 = 0
        if let methods = class_copyMethodList(XCUIDevice.self, &count) {
            print("PROBE device methods \((0..<Int(count)).map { NSStringFromSelector(method_getName(methods[$0])) }.filter { $0.localizedCaseInsensitiveContains("button") || $0.localizedCaseInsensitiveContains("event") })")
        }
        XCUIDevice.shared.press(.home)
        pause(2)
        note("home")
        for (page, usage) in [(0x0C, 0x95), (0x0C, 0x30), (0x0C, 0x40), (0x0C, 0x65), (0x0B, 0x2D), (0xFF01, 0x01)] as [(UInt32, UInt32)] {
            print("PROBE button \(page) \(usage): \(sendButton(page: page, usage: usage))")
            pause(3)
            note("button \(page) \(usage)")
            XCUIDevice.shared.press(.home)
            pause(2)
        }
    }

    func testP2SmartStack() {
        continueAfterFailure = true
        open("/settings", until: "Units")
        XCUIDevice.shared.press(.home)
        pause(2)
        note("face")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(1)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        pause(2)
        note("stack end")
        tap(0.5, 0.82)
        note("your widgets")
        tap(0.5, 0.45)
        note("gallery", tree: true)
        for turn in 1...4 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.6)
            pause(1.5)
            note("gallery \(turn)")
        }
        let mine = [system.buttons, system.cells, system.staticTexts].map { $0.matching(NSPredicate(format: "label CONTAINS 'Watchious Counter'")).firstMatch }.first { $0.exists }
        print("PROBE mine \(mine.map { "\($0.label) \($0.frame)" } ?? "not found")")
        if let mine, mine.isHittable { mine.tap(); pause(3) } else { tap(0.5, 0.77) }
        note("mine", tree: true)
        for turn in 1...6 {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.4)
            pause(1.5)
            note("mine \(turn)")
        }
    }

    func testP3ActionButton() {
        continueAfterFailure = true
        print("PROBE action button \(XCUIDevice.shared.hasHardwareButton(.action))")
        let settings = XCUIApplication(bundleIdentifier: "com.apple.NanoSettings")
        settings.launch()
        pause(4)
        note("settings", settings)
        let row = settings.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Action Button'")).firstMatch
        for _ in 0..<12 where !(row.exists && row.isHittable) { XCUIDevice.shared.rotateDigitalCrown(delta: 0.5) }
        note("settings below", settings)
        guard row.exists else { return }
        row.tap()
        pause(3)
        note("action button", settings, tree: true)
    }

    // As a tap on them in the Control Center does it.
    func testTheWatchRunsTheAppsControls() {
        app.terminate()
        runIntent("controls.sound", isOn: false)
        XCTAssertNotEqual(app.state, .runningForeground)
        open("/settings", until: "Units")
        let sound = app.switches["Sound"].firstMatch
        XCTAssertEqual(sound.value as? String, "0")

        runIntent("controls.sound", isOn: true)
        waitUntil { sound.value as? String == "1" }

        XCUIDevice.shared.press(.home)
        runIntent("controls.workout")
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 10))
        XCTAssertTrue(control("Start").waitForExistence(timeout: 10))
    }

    private func count() throws -> Int {
        try XCTUnwrap(Int(control("Count: ").label.dropFirst("Count: ".count)))
    }

    private func runIntent(_ id: String, isOn: Bool? = nil) {
        let ran = expectation(description: "\(id) ran")
        Task {
            do {
                let intent = IntentDefinitions(bundleIdentifier: Self.appId).intents[id]
                try await (isOn.map { intent.makeIntent(value: $0) } ?? intent.makeIntent()).run()
            } catch {
                XCTFail("\(id): \(error)")
            }
            ran.fulfill()
        }
        wait(for: [ran], timeout: 40)
    }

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

    // The watch gives it to a control or to the page a moment after a page came or a finger left the screen.
    private func waitForTheCrown() {
        Thread.sleep(forTimeInterval: 1)
    }

    // As a part of the screen's width. It starts where the finger has enough room for it.
    private func drag(_ element: XCUIElement, by width: CGFloat) {
        let screen = app.frame
        let x = max(element.frame.midX / screen.width, min(0.95, 0.05 - width))
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: x, dy: element.frame.midY / screen.height))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: width * screen.width, dy: 0)))
    }

    private func pull(by height: CGFloat) {
        let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.45))
        start.press(forDuration: 0.05, thenDragTo: start.withOffset(CGVector(dx: 0, dy: height)))
    }

    private func waitUntil(line: UInt = #line, _ isTrue: () -> Bool) {
        let end = Date.now.addingTimeInterval(5)
        while !isTrue() {
            guard Date.now < end else {
                return XCTFail("Not true after 5 seconds.", line: line)
            }
            Thread.sleep(forTimeInterval: 0.2)
        }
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
