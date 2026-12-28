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

    private func texts(_ name: String, _ element: XCUIApplication) {
        takePicture(name)
        print("PROBE \(name), state \(element.state.rawValue): \(element.staticTexts.allElementsBoundByIndex.map(\.label)) | \(element.buttons.allElementsBoundByIndex.map(\.label).prefix(12))")
    }

    func testP1Shortcuts() throws {
        continueAfterFailure = true
        open("/", until: "Count: ")
        let before = try count()
        app.terminate()
        let system = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        let shortcuts = XCUIApplication(bundleIdentifier: "com.apple.shortcuts.watch")
        for name in ["Add a tap", "Start a break"] {
            shortcuts.launch()
            Thread.sleep(forTimeInterval: 6)
            let button = shortcuts.buttons[name].firstMatch
            for _ in 0..<15 where !(button.exists && button.isHittable) { XCUIDevice.shared.rotateDigitalCrown(delta: 0.3) }
            texts("\(name) before", shortcuts)
            if button.exists { button.tap() }
            for second in 1...6 {
                Thread.sleep(forTimeInterval: 1)
                takePicture("\(name) \(second)")
            }
            texts("\(name) after", shortcuts)
            texts("\(name) after, system", system)
            print("PROBE \(name): app \(app.state.rawValue)")
            if system.buttons["Done"].firstMatch.exists { system.buttons["Done"].firstMatch.tap() }
        }
        open("/", until: "Count: ")
        print("PROBE count \(before) -> \(try count())")
    }

    func testP2Run() {
        continueAfterFailure = true
        app.terminate()
        let first = Task {
            let start = Date()
            do {
                print("PROBE first run \(try await IntentDefinitions(bundleIdentifier: Self.appId).intents["start_run"].makeIntent().run())")
            } catch { print("PROBE first run failed: \(error)") }
            print("PROBE first run took \(Date().timeIntervalSince(start))")
        }
        let answered = answerHealth()
        print("PROBE answered \(answered)")
        Thread.sleep(forTimeInterval: 5)
        texts("after the question", app)
        first.cancel()
        XCUIDevice.shared.press(.home)
        Thread.sleep(forTimeInterval: 2)
        print("PROBE home, app \(app.state.rawValue)")
        runIntent("start_run")
        Thread.sleep(forTimeInterval: 3)
        texts("the run again", app)
        XCUIDevice.shared.rotateDigitalCrown(delta: 2)
        texts("the run, below", app)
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

    private func count() throws -> Int {
        try XCTUnwrap(Int(control("Count: ").label.dropFirst("Count: ".count)))
    }

    private func runIntent(_ id: String) {
        let ran = expectation(description: "\(id) ran")
        Task {
            do {
                try await IntentDefinitions(bundleIdentifier: Self.appId).intents[id].makeIntent().run()
            } catch {
                XCTFail("\(id): \(error)")
            }
            ran.fulfill()
        }
        wait(for: [ran], timeout: 40)
    }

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
