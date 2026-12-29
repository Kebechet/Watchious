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

    func testAShortSwipeShowsTheActionsOfARow() {
        open("/shopping")

        drag(control("Bread"), by: -0.4)
        takePicture("swiped")
        app.buttons["Delete"].firstMatch.tap()

        waitUntilGone("Bread")
        XCTAssertTrue(control("Milk").exists)
    }

    // On Wear OS it deletes the row.
    func testASwipeAcrossARowOnlyShowsItsActions() {
        open("/shopping")

        drag(control("Bread"), by: -0.9)

        XCTAssertTrue(app.buttons["Delete"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertFalse(control("Bread").waitForNonExistence(timeout: 2))
    }

    func testARowOfButtonsScrollsToTheSide() {
        open("/shopping")

        drag(control("Dairy"), by: -0.8)
        takePicture("scrolled")
        control("Frozen").tap()

        waitUntilGone("Milk")
    }

    func testTheCrownSetsTheTimerAsItsPageOpens() {
        open("/timer", until: "Minutes")
        // The row around it has the same text, but no value.
        let minutes = app.staticTexts["Minutes"].firstMatch
        XCTAssertEqual(minutes.value as? String, "5")

        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned")
        waitUntil { minutes.value as? String != "5" }

        // A finger that scrolls gives the crown back to the page, so the crown scrolls it up again.
        let turned = minutes.value as? String
        pull(by: -80)
        XCTAssertTrue(minutes.waitForNonExistence(timeout: 5))
        waitForTheCrown()
        takePicture("scrolled")
        XCUIDevice.shared.rotateDigitalCrown(delta: -2)
        XCTAssertTrue(minutes.waitForExistence(timeout: 5))
        XCTAssertEqual(minutes.value as? String, turned)
    }

    // SwiftUI's own controls don't take it from each other, nor from the page.
    func testTheCrownTurnsTheSliderAndTheStepperThatWereTouched() {
        open("/sliders", until: "Volume")
        XCTAssertTrue(app.staticTexts["Volume 3"].exists)

        waitForTheCrown()
        app.sliders.firstMatch.coordinate(withNormalizedOffset: CGVector(dx: 0.85, dy: 0.5)).tap()
        XCTAssertTrue(app.staticTexts["Volume 4"].waitForExistence(timeout: 5))
        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("slider")
        XCTAssertTrue(app.staticTexts["Volume 4"].waitForNonExistence(timeout: 5))
        let volume = control("Volume ").label

        // Its plus. The header above it has the same text, but no value.
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.79, dy: 0.94)).tap()
        let reps = app.descendants(matching: .any).matching(NSPredicate(format: "label == 'Reps' AND value BEGINSWITH '9'")).firstMatch
        XCTAssertTrue(reps.waitForExistence(timeout: 5))
        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("stepper")
        XCTAssertTrue(reps.waitForNonExistence(timeout: 5))
        XCTAssertEqual(control("Volume ").label, volume)
    }

    func testTheCrownScrollsThePageAroundARowOfButtons() {
        open("/shopping")
        let bread = control("Bread").frame
        let dairy = control("Dairy").frame

        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("down")
        let breadBelow = control("Bread").frame
        XCUIDevice.shared.rotateDigitalCrown(delta: -1)

        XCTAssertLessThan(breadBelow.minY, bread.minY - 20)
        XCTAssertTrue(control("Dairy").waitForExistence(timeout: 5))
        XCTAssertEqual(control("Dairy").frame.minX, dairy.minX, accuracy: 1)
    }

    func testAControlHearsLongPressesAndSwipes() {
        open("/gestures")

        control("5 km").press(forDuration: 1.2)
        XCTAssertTrue(control("Held the run").waitForExistence(timeout: 5))
        drag(control("5 km"), by: -0.4)
        XCTAssertTrue(control("Swiped Left").waitForExistence(timeout: 5))
    }

    // A tap on one part of the row must not also be one on the other (https://github.com/Kebechet/Watchious/issues/256).
    func testBothPartsOfACheckBoxCanBeTapped() {
        open("/alarms")
        let isAlarm = NSPredicate(format: "label BEGINSWITH %@", "6:45")
        let box = app.switches.matching(isAlarm).firstMatch
        XCTAssertEqual(box.value as? String, "1")

        box.tap()
        takePicture("off")
        waitUntil { box.value as? String == "0" }
        XCTAssertTrue(control("8:30").exists)

        app.buttons.matching(isAlarm).firstMatch.tap()
        XCTAssertTrue(control("Starts on").waitForExistence(timeout: 5))
    }

    func testARadioButtonIsChosenWithATap() {
        open("/setting/Units")
        let miles = app.buttons["Miles"].firstMatch
        XCTAssertTrue(miles.waitForExistence(timeout: 5))

        miles.tap()
        takePicture("miles")
        waitUntil { miles.isSelected }
        app.buttons["Kilometres"].firstMatch.tap()
        waitUntil { !miles.isSelected }
    }

    func testAPickerInAListOpensItsOptions() {
        open("/workout")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.4)
        let activity = control("Activity")
        XCTAssertTrue(activity.waitForExistence(timeout: 5))
        takePicture("row")

        activity.tap()
        let archery = control("Archery")
        XCTAssertTrue(archery.waitForExistence(timeout: 5))
        takePicture("options")
        archery.tap()

        waitUntil { "\(activity.label) \(activity.value ?? "")".contains("Archery") }
    }

    // The first one has it before, as nothing on the page scrolls.
    func testTheCrownTurnsTheWheelThatWasTouched() {
        open("/set")
        let reps = app.otherElements["Reps"].firstMatch
        let weight = app.otherElements["kg"].firstMatch
        XCTAssertEqual(reps.value as? String, "10")

        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned the first one")
        waitUntil { reps.value as? String != "10" }
        XCTAssertEqual(weight.value as? String, "20")
        let turned = reps.value as? String

        app.coordinate(withNormalizedOffset: CGVector(dx: 0.8, dy: 0.55)).tap()
        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned the touched one")
        waitUntil { weight.value as? String != "20" }
        XCTAssertEqual(reps.value as? String, turned)
    }

    // SwiftUI would give it to the first wheel.
    func testThePageGetsTheCrownBackFromAWheel() {
        open("/intervals", until: "1. Run 5 min, walk 2 min")
        let plan = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH '1. '")).firstMatch

        app.buttons["Set the run"].firstMatch.tap()
        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("run")
        waitUntil { !plan.label.contains("Run 5 min") }
        XCTAssertTrue(plan.label.hasSuffix("walk 2 min"), plan.label)

        app.buttons["Set the walk"].firstMatch.tap()
        waitForTheCrown()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("walk")
        waitUntil { !plan.label.hasSuffix("walk 2 min") }

        let chosen = plan.label
        let place = plan.frame.minY
        app.buttons["Read the plan"].firstMatch.tap()
        waitForTheCrown()
        XCTAssertEqual(plan.frame.minY, place)
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("plan")
        waitUntil { plan.frame.minY < place }
        XCTAssertEqual(plan.label, chosen)
    }

    func testATimeChangesOnceItIsConfirmed() {
        open("/alarm/1")
        let time = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", "Time")).firstMatch
        let before = time.label

        time.tap()
        XCTAssertTrue(app.buttons["xmark"].firstMatch.waitForExistence(timeout: 5))
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned")
        app.buttons["xmark"].firstMatch.tap()
        XCTAssertTrue(app.buttons["xmark"].firstMatch.waitForNonExistence(timeout: 5))
        XCTAssertEqual(time.label, before)

        time.tap()
        XCTAssertTrue(app.buttons["checkmark"].firstMatch.waitForExistence(timeout: 5))
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned again")
        app.buttons["checkmark"].firstMatch.tap()
        waitUntil { time.label != before }
    }

    // The first of its wheels has the crown, and a touch gives it to another one.
    func testADurationIsTurnedWheelByWheel() {
        open("/alarm/1")
        let snooze = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", "Snooze")).firstMatch
        XCTAssertTrue(snooze.label.hasSuffix("9 min"), snooze.label)

        snooze.tap()
        XCTAssertTrue(app.buttons["checkmark"].firstMatch.waitForExistence(timeout: 5))
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.75, dy: 0.6)).tap()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned")
        app.buttons["checkmark"].firstMatch.tap()

        waitUntil { !snooze.label.contains(" 9 min") && snooze.label.contains("sec") }
    }

    func testAPullAtTheTopLoadsAgain() {
        open("/loading", until: "Along the river")

        pull(by: 100)
        takePicture("loading")

        // Above the others, which are now below the screen.
        XCTAssertTrue(control("Evening run").waitForExistence(timeout: 10))
        takePicture("loaded")
        let place = control("Evening run").frame.minY
        pull(by: 100)
        takePicture("loading again")
        waitUntil { control("Evening run").frame.minY > place + 20 }
    }

    func testAShortPullLoadsNothing() {
        open("/loading", until: "Along the river")

        pull(by: 40)

        XCTAssertFalse(control("Evening run").waitForExistence(timeout: 4))
    }

    // They go beyond the top as far as a pull does.
    func testAFlingAndTheCrownFromFurtherDownLoadNothing() {
        open("/loading", until: "Along the river")

        app.swipeUp(velocity: .fast)
        takePicture("down")
        app.swipeDown(velocity: .fast)
        takePicture("up")
        XCTAssertFalse(control("Evening run").waitForExistence(timeout: 4))

        XCUIDevice.shared.rotateDigitalCrown(delta: 1)
        takePicture("down with the crown")
        XCUIDevice.shared.rotateDigitalCrown(delta: -3)
        takePicture("up with the crown")
        XCTAssertFalse(control("Evening run").waitForExistence(timeout: 4))
    }

    func testTheCrownPullsTooFromTheTop() {
        open("/loading", until: "Along the river")

        XCUIDevice.shared.rotateDigitalCrown(delta: -2)

        XCTAssertTrue(control("Evening run").waitForExistence(timeout: 10))
    }

    func testAListThatCanBePulledIsTappedAndScrolled() {
        open("/loading", until: "Along the river")

        control("Style: Automatic").tap()
        XCTAssertTrue(control("Style: Plain").waitForExistence(timeout: 5))
        // The rows below the screen can't be found.
        XCTAssertFalse(control("Easy run").exists)
        pull(by: -60)
        takePicture("scrolled")

        XCTAssertTrue(control("Easy run").waitForExistence(timeout: 5))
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
        runIntent("ControlIntent_sound", isOn: false)
        XCTAssertNotEqual(app.state, .runningForeground)
        open("/settings", until: "Units")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.4)
        let sound = app.switches["Sound"].firstMatch
        XCTAssertTrue(sound.waitForExistence(timeout: 5))
        XCTAssertEqual(sound.value as? String, "0")

        runIntent("ControlIntent_sound", isOn: true)
        waitUntil { sound.value as? String == "1" }

        XCUIDevice.shared.press(.home)
        runIntent("ControlIntent_workout")
        XCTAssertTrue(app.wait(for: .runningForeground, timeout: 10))
        // The rows below the screen, such as "Start", can't be found.
        XCTAssertTrue(control("-- kcal").waitForExistence(timeout: 10))
    }

    // The watch shows the notification, and the app draws the view in it. Its elements have the coordinates of the app's own window, so
    // the tap goes by the screen.
    func testANotificationShowsTheAppsOwnView() {
        open("/apis")
        let remind = app.buttons["Remind in 10 s"].firstMatch
        for _ in 0..<12 where !(remind.exists && remind.isHittable) {
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        }
        remind.tap()
        let watch = XCUIApplication(bundleIdentifier: "com.apple.Carousel")
        let allow = watch.buttons["Allow"].firstMatch
        if allow.waitForExistence(timeout: 3) {
            allow.tap()
        }
        // While the app is on the screen, the watch shows only a banner.
        XCUIDevice.shared.press(.home)
        let oneMore = app.buttons.matching(NSPredicate(format: "label CONTAINS ' reps'")).firstMatch
        XCTAssertTrue(oneMore.waitForExistence(timeout: 30))
        XCTAssertTrue(control("Next set").exists)
        // The app has the view while the watch still shows the short look, in which the crown turns nothing.
        XCTAssertTrue(watch.staticTexts["Dismiss"].firstMatch.waitForExistence(timeout: 10))
        takePicture("notification")

        let before = oneMore.label
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        watch.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.3)).tap()
        waitUntil { oneMore.label != before }
        XCUIDevice.shared.press(.home)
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
