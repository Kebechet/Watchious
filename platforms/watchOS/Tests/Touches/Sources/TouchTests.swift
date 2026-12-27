import XCTest

// Real touches and turns of the crown in the Counter sample on the watch simulator. .github/scripts/watchos-touches.sh runs them
// against a Debug build, which can open a page by its route.
@MainActor
final class TouchTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")

    override func setUp() async throws {
        continueAfterFailure = false
    }

    override func tearDown() async throws {
        takePicture("end")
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
        let minutes = control("Minutes")
        XCTAssertEqual(minutes.value as? String, "5")

        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned")

        waitUntil { minutes.value as? String != "5" }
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

    private func note(_ name: String) {
        takePicture(name)
        let tree = XCTAttachment(string: app.debugDescription)
        tree.name = name + " tree"
        tree.lifetime = .keepAlways
        add(tree)
        print("ZZ \(name): \(control("log").label)")
    }

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    func testZCrownOptions() {
        open("/zz", until: "log")
        pause(1)
        note("opened")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.1)
        pause(2)
        note("a tenth")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
        pause(2)
        note("a half")
        XCUIDevice.shared.rotateDigitalCrown(delta: -0.5)
        pause(2)
        note("a half back")
    }

    func testZCrownSensitivity() {
        open("/zz", until: "log")
        for name in ["Medium", "Low"] {
            control(name).tap()
            pause(1)
            note(name + " tapped")
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.5)
            pause(2)
            note(name + " turned")
        }
    }

    func testZCrownBeside() {
        open("/zz", until: "log")
        pause(1)
        control("log").tap()
        pause(1)
        note("tapped the text")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("turned after the text")
        control("Clear").tap()
        pause(1)
        note("tapped the button")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("turned after the button")
        app.swipeUp()
        pause(1)
        note("swiped")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("turned after the swipe")
    }

    func testZCrownFlip() {
        open("/zz", until: "log")
        control("Flip").tap()
        pause(1)
        note("taken")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("turned without")
        app.swipeDown()
        pause(1)
        control("Flip").tap()
        pause(1)
        note("given")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("turned with")
    }

    func testZCrownAndBack() {
        open("/zz", until: "log")
        pause(1)
        app.swipeUp()
        control("Next").tap()
        pause(2)
        note("next page")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("next page turned")
        app.buttons["BackButton"].firstMatch.tap()
        pause(2)
        note("back")
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        pause(2)
        note("back turned")
    }

    func testZPickerButtons() {
        open("/zzp", until: "AA")
        note("page")
        for name in ["AA", "BB", "CC"] {
            control(name).tap()
            pause(2)
            note(name + " options")
            if control("Feet").exists {
                control("Feet").tap()
                pause(2)
                note(name + " chosen")
            }
        }
    }

    func testTheCrownTurnsTheWheelThatWasTouched() {
        open("/set")

        app.coordinate(withNormalizedOffset: CGVector(dx: 0.8, dy: 0.55)).tap()
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
        takePicture("turned")
        app.buttons["Save"].firstMatch.tap()

        // It says which set was saved, at first 10 × 20 kg.
        let saved = control("10 × ")
        XCTAssertTrue(saved.waitForExistence(timeout: 5))
        XCTAssertNotEqual(saved.label, "10 × 20 kg")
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
