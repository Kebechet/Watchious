import AppIntentsTesting
import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")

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
    private let intents = IntentDefinitions(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp").intents

    private var count: String {
        app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Count:'")).firstMatch.label
    }

    private func run(_ id: String) async {
        let start = Date()
        do {
            let result = try await intents[id].makeIntent().run()
            print("PROBE \(id) ran in \(Date().timeIntervalSince(start)): \(result)")
        } catch {
            print("PROBE \(id) failed in \(Date().timeIntervalSince(start)): \(error) | \(error.localizedDescription) | \(error as NSError)")
        }
    }

    private func dump(_ name: String, _ owners: [(String, XCUIApplication)]) {
        takePicture(name)
        for (owner, element) in owners {
            guard element.state != .notRunning else { print("PROBE \(name) \(owner): not running"); continue }
            print("PROBE \(name) \(owner), state \(element.state.rawValue):")
            for line in element.debugDescription.split(separator: "\n").prefix(120) where line.contains("label:") {
                print("PROBE   \(line.trimmingCharacters(in: .whitespaces).prefix(190))")
            }
        }
    }

    func testP1Open() async throws {
        open("/")
        print("PROBE open before: \(count)")
        await run("add_tap")
        try await Task.sleep(for: .seconds(2))
        print("PROBE open after: \(count), state \(app.state.rawValue)")
        dump("open-ran", [("system", system)])
        await run("add_tap")
        await run("nothing")
        try await Task.sleep(for: .seconds(2))
        print("PROBE open after two: \(count)")
    }

    func testP2Closed() async throws {
        open("/")
        print("PROBE closed before: \(count)")
        app.terminate()
        print("PROBE closed state: \(app.state.rawValue)")
        await run("add_tap")
        print("PROBE closed state after: \(app.state.rawValue)")
        takePicture("closed-ran")
        await run("add_tap")
        await run("start_break")
        print("PROBE closed state after three: \(app.state.rawValue)")
        app.activate()
        _ = app.staticTexts.firstMatch.waitForExistence(timeout: 30)
        try await Task.sleep(for: .seconds(2))
        dump("closed-activated", [("app", app)])
        open("/")
        print("PROBE closed after a start: \(count)")
        open("/break")
        dump("break", [("app", app)])
    }

    func testP3Run() async throws {
        app.terminate()
        let running = Task { await self.run("start_run") }
        try await Task.sleep(for: .seconds(15))
        print("PROBE run state: \(app.state.rawValue)")
        dump("run-15", [("app", app), ("system", system)])
        try await Task.sleep(for: .seconds(25))
        dump("run-40", [("app", app), ("system", system)])
        running.cancel()
    }

    func testP4Shortcuts() async throws {
        continueAfterFailure = true
        let shortcuts = XCUIApplication(bundleIdentifier: "com.apple.shortcuts.watch")
        shortcuts.launch()
        try await Task.sleep(for: .seconds(8))
        dump("shortcuts", [("shortcuts", shortcuts), ("system", system)])
        XCUIDevice.shared.rotateDigitalCrown(delta: 1)
        try await Task.sleep(for: .seconds(2))
        dump("shortcuts-end", [("shortcuts", shortcuts)])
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
