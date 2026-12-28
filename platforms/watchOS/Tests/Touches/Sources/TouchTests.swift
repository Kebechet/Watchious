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

    private func question(_ system: XCUIApplication, _ name: String) -> XCUIElement {
        system.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", name)).firstMatch
    }

    // The page "How much data": its row isn't hittable and no predicate finds it.
    private func chooseEverything(_ system: XCUIApplication) -> String {
        for _ in 0..<3 { XCUIDevice.shared.rotateDigitalCrown(delta: 1) }
        Thread.sleep(forTimeInterval: 1)
        for line in system.debugDescription.split(separator: "\n") where line.contains("ata") || line.contains("Done") || line.contains("TimeBounded") {
            print("PROBE tree \(line)")
        }
        let ways: [(String, () -> Void)] = [
            ("caption", {
                if let text = system.staticTexts.allElementsBoundByIndex.first(where: { $0.label.hasPrefix("All recorded") }) {
                    print("PROBE caption \(text.frame) \(text.isEnabled)")
                    system.coordinate(withNormalizedOffset: CGVector(dx: 0, dy: 0)).withOffset(CGVector(dx: text.frame.midX, dy: max(75, text.frame.midY))).tap()
                }
            }),
            ("0.4", { system.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.4)).tap() }),
            ("0.5 right", { system.coordinate(withNormalizedOffset: CGVector(dx: 0.85, dy: 0.48)).tap() }),
            ("title", {
                XCUIDevice.shared.rotateDigitalCrown(delta: -0.3)
                Thread.sleep(forTimeInterval: 1)
                if let text = system.staticTexts.allElementsBoundByIndex.first(where: { $0.label.hasPrefix("All Recorded") }) {
                    print("PROBE title \(text.frame) \(text.isEnabled)")
                    system.coordinate(withNormalizedOffset: CGVector(dx: 0, dy: 0)).withOffset(CGVector(dx: text.frame.midX, dy: max(75, text.frame.midY))).tap()
                }
            }),
            ("cell", {
                if let cell = system.cells.allElementsBoundByIndex.first(where: { $0.label.contains("All Recorded") || $0.identifier.contains("All") && $0.identifier.contains("TimeBounded") }) {
                    print("PROBE cell \(cell.frame) \(cell.identifier)")
                    cell.tap()
                }
            }),
        ]
        for (name, tap) in ways {
            tap()
            Thread.sleep(forTimeInterval: 1.5)
            takePicture("way \(name)")
            let done = question(system, "Done")
            print("PROBE way \(name): Done \(done.exists) \(done.exists && done.isEnabled)")
            if done.exists && done.isEnabled { return name }
        }
        return ""
    }

    // Whether the app may go on.
    @discardableResult
    private func answerHealth() -> Bool {
        let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        guard question(system, "Review").waitForExistence(timeout: 12) else {
            print("PROBE no question")
            return true
        }
        question(system, "Review").tap()
        for page in 0..<8 {
            Thread.sleep(forTimeInterval: 5)
            var chosen = ""
            if question(system, "How much data").exists {
                chosen = chooseEverything(system)
            } else {
                for _ in 0..<14 where chosen.isEmpty {
                    if question(system, "All Requested").exists && question(system, "All Requested").isHittable {
                        question(system, "All Requested").tap()
                        chosen = "All Requested"
                    } else {
                        XCUIDevice.shared.rotateDigitalCrown(delta: 0.2)
                    }
                }
            }
            takePicture("question \(page) chosen")
            var last = ""
            for _ in 0..<12 where last.isEmpty {
                for name in ["Next", "Continue", "Done"] {
                    let button = question(system, name)
                    if button.exists && button.isEnabled && button.isHittable {
                        button.tap()
                        last = name
                        break
                    }
                }
                if last.isEmpty { XCUIDevice.shared.rotateDigitalCrown(delta: 0.3) }
            }
            print("PROBE question \(page): \(chosen) then \(last) of \(system.staticTexts.allElementsBoundByIndex.map(\.label))")
            if last.isEmpty {
                let found = system.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS[c] 'data' OR label == 'Done'")).allElementsBoundByIndex
                for element in found.suffix(12) { print("PROBE stuck \(element.elementType.rawValue) \(element.isEnabled) \(element.frame) \(element.label)") }
            }
            takePicture("question \(page) end")
            Thread.sleep(forTimeInterval: 2)
            if !["Next", "Continue", "Done", "All Re", "How much data"].contains(where: { question(system, $0).exists }) {
                Thread.sleep(forTimeInterval: 3)
                return true
            }
            if page > 2 { break }
        }
        print("PROBE the question stays")
        return false
    }

    private func find(_ owner: XCUIApplication, _ names: [String]) -> XCUIElement? {
        for name in names {
            let same = owner.descendants(matching: .any).matching(NSPredicate(format: "label ==[c] %@ OR identifier ==[c] %@", name, name))
            if let found = same.allElementsBoundByIndex.first(where: { $0.exists && $0.isHittable }) { return found }
        }
        return nil
    }

    private func go(_ owner: XCUIApplication, _ names: [String], turns: Int = 14) -> Bool {
        for turn in 0...turns {
            if let found = find(owner, names) {
                print("PROBE taps \(names) at \(found.frame)")
                found.tap()
                pause(3)
                return true
            }
            if turn < turns {
                XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
                pause(0.7)
            }
        }
        print("PROBE no \(names)")
        return false
    }

    private func back(_ owner: XCUIApplication) {
        XCUIDevice.shared.rotateDigitalCrown(delta: -5)
        pause(1)
        let button = owner.buttons["Back"].firstMatch
        print("PROBE back \(button.exists)")
        if button.exists { button.tap() }
        pause(3)
    }

    func testP3ActionButton() async {
        continueAfterFailure = true
        guard XCUIDevice.shared.hasHardwareButton(.action) else { return }
        let settings = XCUIApplication(bundleIdentifier: "com.apple.NanoSettings")
        settings.launch()
        pause(4)
        guard go(settings, ["Action Button"]) else { return note("no action button", settings, tree: true) }
        guard go(settings, ["Choose Action", "ChooseActionItem"]) else { return note("no choice", settings, tree: true) }
        guard go(settings, ["Workout"]) else { return note("no workout", settings, tree: true) }
        note("workout", settings)
        back(settings)
        note("button page", settings, tree: true)
        if go(settings, ["App", "AppItem", "Choose App"], turns: 6) {
            note("apps", settings, tree: true)
            _ = go(settings, ["Watchious Counter"], turns: 12)
            note("chosen app", settings, tree: true)
            back(settings)
            note("button page with app", settings, tree: true)
        } else {
            note("no app", settings, tree: true)
        }
        if go(settings, ["First Press", "FirstPressItem"], turns: 6) {
            note("first press", settings, tree: true)
            _ = go(settings, ["Start run"], turns: 6)
            note("chosen run", settings, tree: true)
            back(settings)
        }
        note("button page at the end", settings, tree: true)

        app.terminate()
        XCUIDevice.shared.press(.home)
        pause(2)
        XCUIDevice.shared.press(.action)
        pause(8)
        note("first")
        note("first, app", app.state == .runningForeground ? app : nil)
        XCUIDevice.shared.press(.action)
        pause(4)
        note("second")
        XCUIDevice.shared.press(.action)
        pause(4)
        note("third", app.state == .runningForeground ? app : nil)
        XCUIDevice.shared.press(.home)
        pause(2)
        XCUIDevice.shared.press(.action)
        pause(4)
        note("from the face", app.state == .runningForeground ? app : nil)
    }

    func testP4TheActionButtonRunsAControl() async {
        continueAfterFailure = true
        guard XCUIDevice.shared.hasHardwareButton(.action) else { return }
        let settings = XCUIApplication(bundleIdentifier: "com.apple.NanoSettings")
        settings.terminate()
        settings.launch()
        pause(4)
        guard go(settings, ["Action Button"]) else { return note("no action button", settings, tree: true) }
        guard go(settings, ["Choose Action", "ChooseActionItem"]) else { return note("no choice", settings, tree: true) }
        guard go(settings, ["Control"]) else { return note("no control", settings, tree: true) }
        note("control", settings, tree: true)
        back(settings)
        note("control page", settings, tree: true)
        if go(settings, ["Control", "ControlItem", "Choose Control", "Choose a Control"], turns: 6) {
            note("controls", settings, tree: true)
            note("controls of the system", system, tree: true)
            for owner in [settings, system] {
                if go(owner, ["Watchious Counter"], turns: 20) {
                    note("controls of the app", owner, tree: true)
                    _ = go(owner, ["Add a tap"], turns: 6)
                    note("chosen control", settings, tree: true)
                    break
                }
            }
        }
        app.terminate()
        XCUIDevice.shared.press(.home)
        pause(2)
        XCUIDevice.shared.press(.action)
        pause(6)
        note("control pressed")
    }

    private func run(_ id: String) async {
        let start = Date()
        do {
            let result = try await IntentDefinitions(bundleIdentifier: Self.appId).intents[id].makeIntent().run()
            print("PROBE \(id) ran in \(Date().timeIntervalSince(start)): \(result)")
        } catch {
            print("PROBE \(id) failed in \(Date().timeIntervalSince(start)): \(error as NSError)")
        }
    }

    // As Siri and the Shortcuts app do it, which don't show the app for this one.
    func testTheWatchRunsAnIntentOfTheOpenAndOfTheClosedApp() throws {
        open("/", until: "Count: ")
        let before = try count()
        runIntent("add_tap")
        waitUntil { (try? count()) == before + 1 }

        app.terminate()
        runIntent("add_tap")
        XCTAssertNotEqual(app.state, .runningForeground)
        open("/", until: "Count: ")
        XCTAssertEqual(try count(), before + 2)
    }

    // As a tap on them in the Control Center does it.
    func testTheWatchRunsTheAppsControls() {
        app.terminate()
        runIntent("controls.sound", isOn: false)
        XCTAssertNotEqual(app.state, .runningForeground)
        open("/settings", until: "Units")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.4)
        let sound = app.switches["Sound"].firstMatch
        XCTAssertTrue(sound.waitForExistence(timeout: 5))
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
